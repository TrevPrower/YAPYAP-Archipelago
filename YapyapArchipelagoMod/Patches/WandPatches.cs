using HarmonyLib;
using Mirror;
using YAPYAP;

namespace YapyapArchipelagoMod.Patches;

/// <summary>
/// Wand lifecycle hooks. NetworkPuppetWandProp.OnPickedUp is the server-side
/// point where a wand's Spell is initialized and handed to a Pawn.
/// </summary>
[HarmonyPatch(typeof(NetworkPuppetWandProp), "OnPickedUp")]
internal static class WandPickedUpPatch
{
    [HarmonyPostfix]
    private static void Postfix(NetworkPuppetWandProp __instance)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || __instance == null)
        {
            return;
        }

        string check = YapYapChecks.WandPickedUp(__instance);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }
    }
}

/// <summary>
/// When an AP-granted wand goes straight into a non-main inventory slot it
/// never passes through OnPickedUp until the player equips it. Report the
/// pickup check as soon as it enters the inventory.
/// </summary>
[HarmonyPatch(typeof(NetworkPuppetWandProp), "OnEnteredInventory")]
internal static class WandEnteredInventoryPatch
{
    [HarmonyPostfix]
    private static void Postfix(NetworkPuppetWandProp __instance)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || __instance == null)
        {
            return;
        }

        string check = YapYapChecks.WandPickedUp(__instance);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }
    }
}

/// <summary>
/// Tracks server-side spell casts from a wand. VoiceSpell casts are reported
/// by VoiceSpellPatches; non-voice wand spells are only logged because the
/// location table tracks voice spell casts.
/// </summary>
[HarmonyPatch(typeof(NetworkPuppetWandProp), nameof(NetworkPuppetWandProp.SetSpellCasting))]
internal static class WandSpellCastingPatch
{
    [HarmonyPostfix]
    private static void Postfix(NetworkPuppetWandProp __instance, bool wantsToCast)
    {
        if (!NetworkServer.active || !wantsToCast || __instance == null || __instance.Spell == null)
        {
            return;
        }

        if (__instance.Spell is VoiceSpell)
        {
            return;
        }

        if (__instance.Spell.IsCasting)
        {
            YapyapArchipelagoPlugin.Instance?.Log.LogDebug(
                $"[Wand] Cast {__instance.Spell.SpellName} ({__instance.name}).");
        }
    }
}

/// <summary>
/// A grimoire page unlock is tied to a wand via BookPageData.AssociatedWand.
/// It maps to the same "Wand Pickup: <wand>" check as picking the wand up.
/// </summary>
[HarmonyPatch(typeof(BookController), "ServerOnPageUnlocked")]
internal static class BookPageUnlockedPatch
{
    [HarmonyPostfix]
    private static void Postfix(BookPageRuntime page)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || page == null)
        {
            return;
        }

        string check = YapYapChecks.BookPageUnlocked(page);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }
    }
}

/// <summary>
/// GrimoireController declares its own public ServerOnPageUnlocked; patch it
/// as well in case the unlock path calls the subclass method directly.
/// </summary>
[HarmonyPatch(typeof(GrimoireController), nameof(GrimoireController.ServerOnPageUnlocked))]
internal static class GrimoirePageUnlockedPatch
{
    [HarmonyPostfix]
    private static void Postfix(BookPageRuntime page)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || page == null)
        {
            return;
        }

        string check = YapYapChecks.BookPageUnlocked(page);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }
    }
}
