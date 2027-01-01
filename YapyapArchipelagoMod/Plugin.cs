using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace YapyapArchipelagoMod;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class YapyapArchipelagoPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "yapyap.archipelago";
    public const string PluginName = "YAPYAP Archipelago";
    public const string PluginVersion = "0.4.0";

    public static YapyapArchipelagoPlugin Instance { get; private set; }

    private readonly ConcurrentQueue<Action> _mainThreadQueue = new();
    private readonly HashSet<string> _reportedChecks = new(StringComparer.Ordinal);
    private readonly object _checkLock = new();

    private Harmony _harmony;
    private ConfigEntry<string> _host;
    private ConfigEntry<int> _port;
    private ConfigEntry<string> _slotName;
    private ConfigEntry<string> _password;
    private ConfigEntry<bool> _autoConnect;
    private ConfigEntry<bool> _archipelagoEnabled;
    private ConfigEntry<string> _role;
    private ConfigEntry<bool> _autoFillFromLobby;
    private bool _wasGuest;

    public ArchipelagoClient Client { get; private set; }
    public event Action<string, int, string> OnEndpointAutoFilled;
    public ManualLogSource Log => Logger;

    private void Awake()
    {
        Instance = this;

        _host = Config.Bind("Archipelago", "Host", "localhost", "Archipelago server hostname or full ws:// URL.");
        _port = Config.Bind("Archipelago", "Port", 38281, "Archipelago server port.");
        _slotName = Config.Bind("Archipelago", "SlotName", "Player", "Archipelago slot name.");
        _password = Config.Bind("Archipelago", "Password", string.Empty, "Archipelago room password (optional).");
        _autoConnect = Config.Bind("Archipelago", "AutoConnect", true, "Connect automatically on game start.");
        _archipelagoEnabled = Config.Bind(
            "Archipelago",
            "ArchipelagoEnabled",
            true,
            "Enable Archipelago randomizer features. Uncheck to play a vanilla run without uninstalling the mod.");
        _role = Config.Bind(
            "Archipelago",
            "Role",
            nameof(ArchipelagoRole.HostOrSolo),
            "Co-op role: HostOrSolo (sends checks & applies all items) or Teammate (co-op guest, syncs voice spells & log only).");
        _autoFillFromLobby = Config.Bind(
            "Archipelago",
            "AutoFillFromLobby",
            true,
            "Auto-fill Archipelago host/port/slot from [AP] Steam lobby data when joining a host.");

        Client = new ArchipelagoClient();
        Client.OnSlotData += data => Enqueue(() => HandleSlotData(data));
        Client.OnStatus += message => Logger.LogInfo(message);
        Client.OnConnectedChanged += connected =>
        {
            Logger.LogInfo(connected ? "Archipelago connected." : "Archipelago disconnected.");
            Enqueue(() =>
            {
                if (connected)
                {
                    GameBridge.OnArchipelagoConnected();
                }
                else
                {
                    GameBridge.OnArchipelagoDisconnected();
                }
            });
        };
        Client.OnSessionReset += () =>
            Enqueue(() => GameBridge.ResetGoalState());
        Client.OnSeedChanged += seed =>
            Enqueue(() => GameBridge.OnNewSeedConnection(seed));
        Client.Role = Role;
        Client.OnItemReceived += (itemName, itemId, index) =>
            Enqueue(() => HandleItemReceived(itemName, itemId, index));

        _harmony = new Harmony(PluginGuid);
        _harmony.PatchAll(typeof(YapyapArchipelagoPlugin).Assembly);

        GameObject uiObject = new GameObject("YapyapArchipelagoUI");
        DontDestroyOnLoad(uiObject);
        uiObject.AddComponent<ArchipelagoUI>();

        Logger.LogInfo("YAPYAP Archipelago patches applied.");
    }

    private void Start()
    {
        if (ArchipelagoEnabled && _autoConnect.Value)
        {
            Connect();
        }
    }

    private void Update()
    {
        while (_mainThreadQueue.TryDequeue(out Action action))
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Logger.LogError($"Main-thread action failed: {ex}");
            }
        }

        UpdateRoleFromMultiplayer();

        // Apply items that arrived before GameManager/Pawn were ready.
        GameBridge.ProcessPendingItems();

        // Tag hosted Steam lobbies with [AP] / ap_host / ap_port while connected.
        LobbySync.Update();

        // Check the active goal and send the StatusUpdate packet once the
        // goal condition is met.
        GameBridge.UpdateGoalProgress();
    }

    private void HandleSlotData(Dictionary<string, object> data)
    {
        try
        {
            int goal = data.TryGetValue("goal", out object goalValue) && goalValue is int goalInt
                ? goalInt
                : 0;
            int blueOrbsRequired = data.TryGetValue("blue_orbs_required", out object blueValue) && blueValue is int blueInt
                ? blueInt
                : 0;
            int nightsRequired = data.TryGetValue("nights_required", out object nightsValue) && nightsValue is int nightsInt
                ? nightsInt
                : 0;
            int scoreRequired = data.TryGetValue("score_required", out object scoreValue) && scoreValue is int scoreInt
                ? scoreInt
                : 0;
            int contractsRequired = data.TryGetValue("contracts_required", out object contractsValue) && contractsValue is int contractsInt
                ? contractsInt
                : 0;

            GameBridge.SetGoalInfo(goal, blueOrbsRequired, nightsRequired, scoreRequired, contractsRequired);
            Logger.LogInfo($"[Goal] Active goal={goal}, blue_orbs_required={blueOrbsRequired}, nights_required={nightsRequired}, score_required={scoreRequired}, contracts_required={contractsRequired}");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Failed to apply slot data: {ex.Message}");
        }
    }

    private void OnDestroy()
    {
        _harmony?.UnpatchSelf();
        Client?.Dispose();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public string ConfiguredHost => _host.Value;
    public int ConfiguredPort => _port.Value;
    public string ConfiguredSlotName => _slotName.Value;
    public string ConfiguredPassword => _password.Value;

    public bool ArchipelagoEnabled
    {
        get => _archipelagoEnabled.Value;
        set
        {
            if (_archipelagoEnabled.Value == value)
            {
                return;
            }

            _archipelagoEnabled.Value = value;
            Logger.LogInfo(value
                ? "[Mode] Archipelago randomizer enabled."
                : "[Mode] Archipelago randomizer disabled; playing vanilla.");

            if (!value)
            {
                Disconnect();
            }

            GameBridge.OnArchipelagoEnabledChanged(value);
        }
    }

    public ArchipelagoRole Role
    {
        get
        {
            return Enum.TryParse(_role.Value, ignoreCase: true, out ArchipelagoRole role)
                ? role
                : ArchipelagoRole.HostOrSolo;
        }
        set
        {
            string roleName = value.ToString();
            if (!string.Equals(_role.Value, roleName, StringComparison.OrdinalIgnoreCase))
            {
                _role.Value = roleName;
                Logger.LogInfo($"[Role] Switched to {value}.");
            }

            if (Client != null)
            {
                Client.Role = value;
            }
        }
    }

    public bool AutoFillFromLobby => _autoFillFromLobby.Value;

    private void UpdateRoleFromMultiplayer()
    {
        bool isGuest = NetworkClient.active && !NetworkServer.active;
        if (isGuest == _wasGuest)
        {
            return;
        }

        _wasGuest = isGuest;
        Role = isGuest ? ArchipelagoRole.Teammate : ArchipelagoRole.HostOrSolo;
    }

    public void Connect()
    {
        if (!ArchipelagoEnabled)
        {
            Logger.LogInfo("[Mode] Archipelago disabled; skipping connection.");
            return;
        }

        Client.Connect(_host.Value, _port.Value, _slotName.Value, _password.Value, Role);
    }

    public void ConnectTo(string host, int port, string slotName, string password)
    {
        _host.Value = host ?? string.Empty;
        _port.Value = port > 0 ? port : 38281;
        _slotName.Value = slotName ?? string.Empty;
        _password.Value = password ?? string.Empty;
        if (!ArchipelagoEnabled)
        {
            Logger.LogInfo("[Mode] Archipelago disabled; skipping connection.");
            return;
        }

        Client.Connect(_host.Value, _port.Value, _slotName.Value, _password.Value, Role);
    }

    public void AutoFillFromLobbyData(string host, int port, string slotName)
    {
        if (!string.IsNullOrWhiteSpace(host))
        {
            _host.Value = host.Trim();
        }
        if (port > 0)
        {
            _port.Value = port;
        }
        if (!string.IsNullOrWhiteSpace(slotName))
        {
            _slotName.Value = slotName.Trim();
        }

        Logger.LogInfo(
            $"[Lobby] Auto-filled Archipelago connection from [AP] lobby: " +
            $"{_host.Value}:{_port.Value} slot='{_slotName.Value}'");
        OnEndpointAutoFilled?.Invoke(_host.Value, _port.Value, _slotName.Value);
    }

    public void Disconnect()
    {
        Client?.Disconnect();
    }

    public void Enqueue(Action action)
    {
        if (action != null)
        {
            _mainThreadQueue.Enqueue(action);
        }
    }

    /// <summary>
    /// Report a gameplay location check to the Archipelago server. Duplicate game
    /// events are collapsed locally; the server also deduplicates checks.
    /// </summary>
    public void ReportCheck(string locationName)
    {
        if (string.IsNullOrWhiteSpace(locationName) || !ArchipelagoEnabled)
        {
            return;
        }

        if (Role == ArchipelagoRole.Teammate)
        {
            return;
        }

        lock (_checkLock)
        {
            if (!_reportedChecks.Add(locationName))
            {
                return;
            }
        }

        Logger.LogInfo($"[Check] {locationName}");
        Client?.SendLocationCheck(locationName);
    }

    public static void Report(string locationName)
    {
        Instance?.ReportCheck(locationName);
    }

    private void HandleItemReceived(string itemName, int itemId, int index)
    {
        Logger.LogInfo($"[Item] {itemName} (id={itemId}, index={index})");
        if (!ArchipelagoEnabled || Role == ArchipelagoRole.Teammate)
        {
            Logger.LogInfo($"[Item] Ignoring '{itemName}' in {Role} mode (host applies items).");
            return;
        }

        GameBridge.ApplyItem(itemName, itemId);
    }
}
