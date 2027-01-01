using HarmonyLib;
using Mirror;
using YAPYAP;

namespace YapyapArchipelagoMod.Patches;

/// <summary>
/// Keeps the voice spell wheel/selection lists in sync with Archipelago's
/// Voice Spell items. Runs whenever a wand is picked up or handedness changes.
/// </summary>
[HarmonyPatch(typeof(VoiceSpell), nameof(VoiceSpell.OnPickedUpWandsChanged))]
internal static class VoiceSpellCollectionPatch
{
    [HarmonyPostfix]
    private static void Postfix(VoiceSpell __instance)
    {
        GameBridge.FilterVoiceSpellCollection(__instance);
    }
}

/// <summary>
/// VoiceSpell.CastChosenSpell is the server-side selection/cast entry point for
/// both voice-recognized and wheel-selected sub-spells. It receives the chosen
/// spell index and whether the cast came from voice recognition.
/// </summary>
[HarmonyPatch(typeof(VoiceSpell), "CastChosenSpell")]
internal static class VoiceSpellCastChosenPatch
{
    [HarmonyPostfix]
    private static void Postfix(VoiceSpell __instance, int index, bool voiceCasted)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || __instance == null)
        {
            return;
        }

        // CastChosenSpell only sets NetworkcurrentSpell when the sub-spell
        // actually passed its CanCast() checks. A null value means the cast
        // failed (no charges/cooldown), so don't award the location.
        Spell chosen = __instance.NetworkcurrentSpell;
        if (chosen == null)
        {
            return;
        }

        string check = YapYapChecks.VoiceSpellCast(chosen);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }
    }
}

/// <summary>
/// VoiceSpell.OnVoiceWord receives incremental recognized words from PawnVoice.
/// This postfix is only for diagnostics; the authoritative cast check comes
/// from CastChosenSpell above.
/// </summary>
[HarmonyPatch(typeof(VoiceSpell), "OnVoiceWord")]
internal static class VoiceSpellWordPatch
{
    [HarmonyPostfix]
    private static void Postfix(string input)
    {
        if (!NetworkServer.active || string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogDebug($"[VoiceSpell] Recognized word: {input}");
    }
}
