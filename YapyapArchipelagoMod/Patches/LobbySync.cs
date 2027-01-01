using System;
using System.Reflection;
using BAP.Steam;
using HarmonyLib;
using UnityEngine;
using YAPYAP;

namespace YapyapArchipelagoMod;

/// <summary>
/// Tags Steam lobbies hosted while connected to Archipelago with [AP] and
/// exposes ap_host / ap_port (and ap_slot) lobby metadata. Non-host clients
/// joining an [AP] lobby can auto-fill the connection fields from that data.
/// </summary>
public static class LobbySync
{
    public const string ApNameTag = "[AP]";
    private const string KeyApHost = "ap_host";
    private const string KeyApPort = "ap_port";
    private const string KeyApSlot = "ap_slot";

    private static ulong _currentLobbyId;
    private static string _lastAutoFillKey = string.Empty;

    private static readonly FieldInfo SteamControllerManagerField =
        typeof(SteamController).GetField("_manager", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo SteamManagerLobbyIdField =
        typeof(SteamManager).GetField("_lobbyId", BindingFlags.Instance | BindingFlags.NonPublic);

    public static void NoteLobbyData(ulong lobbyId, string key)
    {
        if (lobbyId != 0 &&
            (key == "lobby_type" || key == "connect" || key == "name"))
        {
            _currentLobbyId = lobbyId;
        }
    }

    private static ulong ResolveLobbyId(SteamController steam)
    {
        if (_currentLobbyId != 0)
        {
            return _currentLobbyId;
        }

        try
        {
            object manager = SteamControllerManagerField?.GetValue(steam);
            if (manager != null && SteamManagerLobbyIdField?.GetValue(manager) is ulong lobbyId && lobbyId != 0)
            {
                _currentLobbyId = lobbyId;
                return lobbyId;
            }
        }
        catch
        {
            // Reflection fallback only; the SetLobbyData patch normally tracks it.
        }

        return 0;
    }

    public static void Update()
    {
        YapyapArchipelagoPlugin plugin = YapyapArchipelagoPlugin.Instance;
        if (plugin == null)
        {
            return;
        }

        if (!Service.Get<SteamController>(out SteamController steam) || steam == null)
        {
            return;
        }

        if (steam.IsLobbyOwner())
        {
            UpdateHostedLobby(plugin, steam);
        }
        else
        {
            TryAutoFillFromLobby(plugin, steam);
        }
    }

    private static void UpdateHostedLobby(YapyapArchipelagoPlugin plugin, SteamController steam)
    {
        ulong lobbyId = ResolveLobbyId(steam);
        if (lobbyId == 0L)
        {
            return;
        }

        string currentName = GetData(steam, "name");
        if (string.IsNullOrEmpty(currentName))
        {
            return;
        }

        bool connected = plugin.ArchipelagoEnabled && plugin.Client != null && plugin.Client.IsConnected;
        string desiredName = connected
            ? AddApTag(currentName)
            : RemoveApTag(currentName);

        string desiredHost = connected ? (plugin.ConfiguredHost ?? string.Empty) : string.Empty;
        string desiredPort = connected ? plugin.ConfiguredPort.ToString() : string.Empty;
        string desiredSlot = connected ? (plugin.ConfiguredSlotName ?? string.Empty) : string.Empty;

        if (!string.Equals(currentName, desiredName, StringComparison.Ordinal))
        {
            steam.SetLobbyData(lobbyId, "name", desiredName);
        }

        SetIfChanged(steam, lobbyId, KeyApHost, desiredHost);
        SetIfChanged(steam, lobbyId, KeyApPort, desiredPort);
        SetIfChanged(steam, lobbyId, KeyApSlot, desiredSlot);
    }

    private static void TryAutoFillFromLobby(YapyapArchipelagoPlugin plugin, SteamController steam)
    {
        if (!plugin.ArchipelagoEnabled || !plugin.AutoFillFromLobby)
        {
            _lastAutoFillKey = string.Empty;
            return;
        }

        if (!steam.TryGetLobbyData(KeyApHost, out string host) || string.IsNullOrWhiteSpace(host))
        {
            _lastAutoFillKey = string.Empty;
            return;
        }

        int port = 38281;
        if (steam.TryGetLobbyData(KeyApPort, out string portText) &&
            int.TryParse(portText, out int parsedPort) &&
            parsedPort > 0)
        {
            port = parsedPort;
        }

        string slot = string.Empty;
        if (steam.TryGetLobbyData(KeyApSlot, out string slotText))
        {
            slot = slotText ?? string.Empty;
        }

        string key = $"{host.Trim()}|{port}|{slot.Trim()}";
        if (string.Equals(key, _lastAutoFillKey, StringComparison.Ordinal))
        {
            return;
        }

        _lastAutoFillKey = key;
        plugin.AutoFillFromLobbyData(host.Trim(), port, slot.Trim());
    }

    private static string GetData(SteamController steam, string key)
    {
        return steam.TryGetLobbyData(key, out string value) ? (value ?? string.Empty) : string.Empty;
    }

    private static void SetIfChanged(SteamController steam, ulong lobbyId, string key, string value)
    {
        string current = GetData(steam, key);
        if (!string.Equals(current, value, StringComparison.Ordinal))
        {
            steam.SetLobbyData(lobbyId, key, value);
        }
    }

    private static string AddApTag(string name)
    {
        if (string.IsNullOrEmpty(name) || name.IndexOf(ApNameTag, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return name;
        }

        return name + " " + ApNameTag;
    }

    private static string RemoveApTag(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        return name
            .Replace(" " + ApNameTag, string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(ApNameTag, string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();
    }
}

/// <summary>
/// SteamManager is where YAPYAP writes lobby metadata for newly created
/// lobbies (SteamController.CreateLobby calls _manager.SetLobbyData directly),
/// so hook it to learn the active lobby id.
/// </summary>
[HarmonyPatch(typeof(SteamManager), nameof(SteamManager.SetLobbyData))]
internal static class SteamLobbyDataSetPatch
{
    [HarmonyPostfix]
    private static void Postfix(ulong lobbyId, string key)
    {
        LobbySync.NoteLobbyData(lobbyId, key);
    }
}
