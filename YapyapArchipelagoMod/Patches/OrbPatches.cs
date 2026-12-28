using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using YAPYAP;

namespace YapyapArchipelagoMod.Patches;

/// <summary>
/// Tracks picking up or holding PropOrb (NetworkPuppetOrbProp).
/// Hooks ServerHandleHeld, OnPickedUp, and OnEnteredInventory on NetworkPuppetProp
/// and filters for NetworkPuppetOrbProp instances, deduplicated by Mirror netId.
/// </summary>
[HarmonyPatch(typeof(NetworkPuppetProp))]
internal static class OrbPickupPatches
{
    private static readonly HashSet<uint> CountedOrbNetIds = new();

    private static void TryCountOrb(NetworkPuppetProp prop, string source)
    {
        if (!NetworkServer.active || prop is not NetworkPuppetOrbProp orb)
        {
            return;
        }

        uint netId = orb.netId;
        if (netId != 0 && !CountedOrbNetIds.Add(netId))
        {
            return;
        }

        GameBridge.NoteBlueOrbCollected();
        GameBridge.UpdateGoalProgress();
        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Orb] PropOrb picked up via {source} (netId={netId}) -> {GameBridge.GetGoalProgressText()}");
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(NetworkPuppetProp.ServerHandleHeld))]
    private static void ServerHandleHeldPostfix(NetworkPuppetProp __instance)
    {
        TryCountOrb(__instance, "ServerHandleHeld");
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnPickedUp")]
    private static void OnPickedUpPostfix(NetworkPuppetProp __instance)
    {
        TryCountOrb(__instance, "OnPickedUp");
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnEnteredInventory")]
    private static void OnEnteredInventoryPostfix(NetworkPuppetProp __instance)
    {
        TryCountOrb(__instance, "OnEnteredInventory");
    }
}
