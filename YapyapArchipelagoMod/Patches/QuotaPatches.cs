using HarmonyLib;
using Mirror;
using YAPYAP;

namespace YapyapArchipelagoMod.Patches;

/// <summary>
/// GameManager.SvStartRound increments CurrentRound (the night number).
/// </summary>
[HarmonyPatch(typeof(GameManager), nameof(GameManager.SvStartRound))]
internal static class NightStartedPatch
{
    [HarmonyPostfix]
    private static void Postfix(GameManager __instance)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || __instance == null)
        {
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Quota] Night {__instance.CurrentRound} started " +
            $"(rounds left: {__instance.RoundsLeft}, quota {__instance.TotalScore}/{__instance.CurrentQuotaScoreGoal}).");

        int nights = __instance.TotalRoundsPlayed > 0
            ? __instance.TotalRoundsPlayed
            : __instance.CurrentRound;
        GameBridge.SetNightSurvived(nights);
    }
}

/// <summary>
/// GameManager.SvRoundFinish runs after a night ends and after score/death
/// penalties have been applied. CurrentRound still holds the completed night.
/// </summary>
[HarmonyPatch(typeof(GameManager), nameof(GameManager.SvRoundFinish))]
internal static class NightFinishedPatch
{
    [HarmonyPostfix]
    private static void Postfix(GameManager __instance)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || __instance == null)
        {
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Quota] Night {__instance.CurrentRound} finished " +
            $"(score {__instance.TotalScore}/{__instance.CurrentQuotaScoreGoal}, quota met={__instance.IsQuotaMet}).");

        GameBridge.SetVandalismScore(__instance.TotalScore);
    }
}

/// <summary>
/// AstralPlaneManager.SvAstralPlaneSequence is the authoritative quota outcome
/// path (reachedQuota true -> reward/unlock; false -> game over). This is the
/// only place "Quota Met: Session N" is reported, so a mid-run score spike
/// that is later lost to death penalties does not award the check.
/// </summary>
[HarmonyPatch(typeof(AstralPlaneManager), nameof(AstralPlaneManager.SvAstralPlaneSequence))]
internal static class QuotaOutcomePatch
{
    [HarmonyPrefix]
    private static void Prefix(bool reachedQuota)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || !reachedQuota)
        {
            return;
        }

        string check = YapYapChecks.QuotaMet(GameManager.Instance);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }
    }
}

/// <summary>
/// Logs the quota reset/advance step so seed/session transitions are visible
/// in the BepInEx log.
/// </summary>
[HarmonyPatch(typeof(GameManager), "SvResetGameState")]
internal static class QuotaResetPatch
{
    [HarmonyPostfix]
    private static void Postfix(GameManager __instance, bool reachedQuota)
    {
        if (!NetworkServer.active || __instance == null)
        {
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Quota] Reset game state (reachedQuota={reachedQuota}) -> " +
            $"sessions={__instance.QuotaSessionsCompleted}, next goal={__instance.CurrentQuotaScoreGoal}.");
    }
}

/// <summary>
/// The AP "Hub Key" item is permanent progression. Base-game quota failure
/// calls SetUnlockedHubKey(false); keep the basement unlocked once the AP item
/// has been received.
/// </summary>
[HarmonyPatch(typeof(GameManager), nameof(GameManager.SetUnlockedHubKey))]
internal static class HubKeyPersistencePatch
{
    [HarmonyPrefix]
    private static void Prefix(ref bool unlocked)
    {
        if (!unlocked && GameBridge.IsArchipelagoEnabled && GameBridge.HubKeyUnlocked)
        {
            unlocked = true;
        }
    }
}

/// <summary>
/// GameManager.SetTotalScore is the server-side entry point for the
/// cumulative total score. Track it for the vandalism_score goal.
/// </summary>
[HarmonyPatch(typeof(GameManager), nameof(GameManager.SetTotalScore))]
internal static class TotalScoreSetPatch
{
    [HarmonyPostfix]
    private static void Postfix(GameManager __instance)
    {
        if (GameBridge.IsArchipelagoEnabled && __instance != null)
        {
            GameBridge.SetVandalismScore(__instance.TotalScore);
        }
    }
}
