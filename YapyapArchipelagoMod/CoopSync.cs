using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using YAPYAP;

namespace YapyapArchipelagoMod;

/// <summary>
/// Mirror network message used by the co-op host to broadcast Archipelago
/// VoiceSpell unlocks to non-host clients.
/// </summary>
public struct ApVoiceSpellUnlockMessage : NetworkMessage
{
    public string spellName;
}

/// <summary>
/// Host -> client synchronization for co-op. The host broadcasts VoiceSpell
/// unlocks as they arrive from Archipelago and replays the current set to
/// players who join later. Non-host clients can also connect to the same
/// Archipelago slot in read-only mode (see ArchipelagoClient.IsReadOnlySync).
/// </summary>
public static class CoopSync
{
    private static bool _serializationRegistered;

    private static void EnsureMessageSerialization()
    {
        if (_serializationRegistered)
        {
            return;
        }

        _serializationRegistered = true;

        // The mod assembly is not processed by Mirror's Unity weaver, so wire
        // up the generated writer/reader delegates manually.
        Writer<ApVoiceSpellUnlockMessage>.write = (writer, message) =>
            writer.WriteString(message.spellName ?? string.Empty);
        Reader<ApVoiceSpellUnlockMessage>.read = reader =>
            new ApVoiceSpellUnlockMessage { spellName = reader.ReadString() };
    }

    public static void RegisterServerHandlers()
    {
        EnsureMessageSerialization();
    }

    public static void RegisterClientHandlers()
    {
        EnsureMessageSerialization();
        NetworkClient.ReplaceHandler<ApVoiceSpellUnlockMessage>(
            OnClientReceivedVoiceSpellUnlock,
            requireAuthentication: false);
    }

    public static void UnregisterClientHandlers()
    {
        NetworkClient.UnregisterHandler<ApVoiceSpellUnlockMessage>();
    }

    public static void BroadcastVoiceSpellUnlock(string spellName)
    {
        if (!NetworkServer.active || string.IsNullOrWhiteSpace(spellName))
        {
            return;
        }

        EnsureMessageSerialization();
        NetworkServer.SendToAll(new ApVoiceSpellUnlockMessage { spellName = spellName });
        YapyapArchipelagoPlugin.Instance?.Log.LogDebug(
            $"[Coop] Broadcast VoiceSpell unlock '{spellName}' to co-op clients.");
    }

    public static void SendUnlockedSpellsTo(NetworkConnectionToClient conn)
    {
        if (!NetworkServer.active || conn == null)
        {
            return;
        }

        EnsureMessageSerialization();
        List<string> spells = GameBridge.GetUnlockedVoiceSpells();
        foreach (string spell in spells)
        {
            conn.Send(new ApVoiceSpellUnlockMessage { spellName = spell });
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Coop] Sent {spells.Count} known VoiceSpell unlock(s) to joining client {conn.connectionId}.");
    }

    private static void OnClientReceivedVoiceSpellUnlock(ApVoiceSpellUnlockMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.spellName))
        {
            return;
        }

        GameBridge.ApplyRemoteVoiceSpellUnlock(message.spellName);
    }
}

[HarmonyPatch(typeof(YapNetworkManager), nameof(YapNetworkManager.OnStartServer))]
internal static class CoopServerStartPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        CoopSync.RegisterServerHandlers();
    }
}

[HarmonyPatch(typeof(YapNetworkManager), nameof(YapNetworkManager.OnStartClient))]
internal static class CoopClientStartPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        CoopSync.RegisterClientHandlers();
    }
}

[HarmonyPatch(typeof(YapNetworkManager), nameof(YapNetworkManager.OnStopClient))]
internal static class CoopClientStopPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        CoopSync.UnregisterClientHandlers();
    }
}

[HarmonyPatch(typeof(YapNetworkManager), nameof(YapNetworkManager.OnServerAddPlayer))]
internal static class CoopServerAddPlayerPatch
{
    [HarmonyPostfix]
    private static void Postfix(NetworkConnectionToClient conn)
    {
        CoopSync.SendUnlockedSpellsTo(conn);
    }
}
