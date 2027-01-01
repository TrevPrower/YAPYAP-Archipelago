using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using YAPYAP;
namespace YapyapArchipelagoMod.Patches;
[HarmonyPatch(typeof(NetworkPuppetProp))]
internal static class OrbPickupPatches {
    private static readonly HashSet<uint> Ids = new();
    private static int _count;
    private static void Hit(NetworkPuppetProp p) {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || p is not NetworkPuppetOrbProp o || (o.netId != 0 && !Ids.Add(o.netId))) return;
        if (++_count <= 10) YapyapArchipelagoPlugin.Report($"Blue Orb Collected: #{_count}");
        GameBridge.NoteBlueOrbCollected(); GameBridge.UpdateGoalProgress();
    }
    [HarmonyPostfix, HarmonyPatch(nameof(NetworkPuppetProp.ServerHandleHeld))] private static void H1(NetworkPuppetProp __instance) => Hit(__instance);
    [HarmonyPostfix, HarmonyPatch("OnPickedUp")] private static void H2(NetworkPuppetProp __instance) => Hit(__instance);
    [HarmonyPostfix, HarmonyPatch("OnEnteredInventory")] private static void H3(NetworkPuppetProp __instance) => Hit(__instance);
}
