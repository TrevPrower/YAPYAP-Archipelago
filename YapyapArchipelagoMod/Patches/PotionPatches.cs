using System.Reflection;
using HarmonyLib;
using Mirror;
using YAPYAP;
namespace YapyapArchipelagoMod.Patches;
[HarmonyPatch(typeof(NetworkPuppetPropPotion), "ApplyEffect")]
internal static class PotionAppliedPatch {
    private static readonly FieldInfo F = typeof(NetworkPuppetPropPotion).GetField("potionEffect", BindingFlags.Instance | BindingFlags.NonPublic);
    [HarmonyPrefix] private static void Prefix(NetworkPuppetPropPotion __instance) {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || __instance == null || F == null) return;
        if (F.GetValue(__instance) is PotionEffect e) YapyapArchipelagoPlugin.Report($"Drink Potion: {e.GetType().Name}");
    }
}
