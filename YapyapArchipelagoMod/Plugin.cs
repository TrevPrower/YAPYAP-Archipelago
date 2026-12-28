using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace YapyapArchipelagoMod;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class YapyapArchipelagoPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "yapyap.archipelago";
    public const string PluginName = "YAPYAP Archipelago";
    public const string PluginVersion = "0.1.0";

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

    public ArchipelagoClient Client { get; private set; }
    public ManualLogSource Log => Logger;

    private void Awake()
    {
        Instance = this;

        _host = Config.Bind("Archipelago", "Host", "localhost", "Archipelago server hostname or full ws:// URL.");
        _port = Config.Bind("Archipelago", "Port", 38281, "Archipelago server port.");
        _slotName = Config.Bind("Archipelago", "SlotName", "Player", "Archipelago slot name.");
        _password = Config.Bind("Archipelago", "Password", string.Empty, "Archipelago room password (optional).");
        _autoConnect = Config.Bind("Archipelago", "AutoConnect", true, "Connect automatically on game start.");

        Client = new ArchipelagoClient();
        Client.OnSlotData += HandleSlotData;
        Client.OnStatus += message => Logger.LogInfo(message);
        Client.OnConnectedChanged += connected => Logger.LogInfo(connected ? "Archipelago connected." : "Archipelago disconnected.");
        Client.OnItemReceived += (itemName, itemId, index) =>
            Enqueue(() => ApplyItem(itemName, itemId, index));

        _harmony = new Harmony(PluginGuid);
        _harmony.PatchAll(typeof(YapyapArchipelagoPlugin).Assembly);

        GameObject uiObject = new GameObject("YapyapArchipelagoUI");
        DontDestroyOnLoad(uiObject);
        uiObject.AddComponent<ArchipelagoUI>();

        Logger.LogInfo("YAPYAP Archipelago patches applied.");
    }

    private void Start()
    {
        if (_autoConnect.Value)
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

        // Apply items that arrived before GameManager/Pawn were ready.
        GameBridge.ProcessPendingItems();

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

    public void Connect()
    {
        Client.Connect(_host.Value, _port.Value, _slotName.Value, _password.Value);
    }

    public void ConnectTo(string host, int port, string slotName, string password)
    {
        _host.Value = host ?? string.Empty;
        _port.Value = port > 0 ? port : 38281;
        _slotName.Value = slotName ?? string.Empty;
        _password.Value = password ?? string.Empty;
        Client.Connect(_host.Value, _port.Value, _slotName.Value, _password.Value);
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
        if (string.IsNullOrWhiteSpace(locationName))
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

    private void ApplyItem(string itemName, int itemId, int index)
    {
        Logger.LogInfo($"[Item] {itemName} (id={itemId}, index={index})");
        GameBridge.ApplyItem(itemName, itemId);
    }
}
