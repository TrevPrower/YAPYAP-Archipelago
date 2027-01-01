using HarmonyLib;
using Mirror;
using YAPYAP;

namespace YapyapArchipelagoMod.Patches;

/// <summary>
/// DungeonTasks.ServerOnTaskCompleted runs on the server whenever a
/// GameplayTask reaches its target progress. This is the contract/task check
/// boundary, before task points are converted into quota score.
/// </summary>
[HarmonyPatch(typeof(DungeonTasks), nameof(DungeonTasks.ServerOnTaskCompleted))]
internal static class ContractCompletedPatch
{
    [HarmonyPostfix]
    private static void Postfix(GameplayTask task)
    {
        if (!GameBridge.IsArchipelagoEnabled || !NetworkServer.active || task == null || task.SourceSO == null)
        {
            return;
        }

        string check = YapYapChecks.ContractCompleted(task);
        if (!string.IsNullOrEmpty(check))
        {
            YapyapArchipelagoPlugin.Report(check);
        }

        GameBridge.NoteContractCompleted();
    }
}

/// <summary>
/// Logs active contract generation so the AP client can observe task IDs when
/// debugging seed generation.
/// </summary>
[HarmonyPatch(typeof(DungeonTasks), "ServerSetTasks")]
internal static class ContractTasksCreatedPatch
{
    [HarmonyPostfix]
    private static void Postfix(DungeonTasks __instance)
    {
        if (!NetworkServer.active || __instance == null)
        {
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogDebug(
            $"[Contracts] Active tasks: {__instance.ActiveTasks.Count}");
    }
}
