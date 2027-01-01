using System;
using System.Collections.Generic;
using System.Reflection;
using Mirror;
using UnityEngine;
using YAPYAP;

namespace YapyapArchipelagoMod;

/// <summary>
/// Applies received Archipelago items to the local authoritative game state.
/// </summary>
public static class GameBridge
{
    public const int GoldCacheAmount = 100;
    public const int QuotaBoostAmount = 100;

    public static readonly Dictionary<string, string> WandPrefabByName =
        new(StringComparer.Ordinal)
        {
            ["Astral Wand"] = "PropWandOfAstral",
            ["Blessed Wand"] = "PropWandOfBlessed",
            ["Grotesque Wand"] = "PropWandOfGrotesque",
            ["Wand of Destruction"] = "PropWandOfDestruction",
            ["Wand of Fire"] = "PropWandOfFire",
            ["Wand of Illusions"] = "PropWandOfIllusions",
            ["Wand of Minor Arcanes"] = "PropWandOfMinorArcanes",
            ["Wand of Telekinesis"] = "PropWandOfTelekinesis",
            ["Wand of Winds"] = "PropWandOfBasics",
        };

    public static readonly Dictionary<string, string> SpellToWand =
        new(StringComparer.Ordinal)
        {
            ["ASTRAL-EYES"] = "Astral Wand",
            ["SWAP"] = "Astral Wand",
            ["BLINK"] = "Astral Wand",
            ["OFFER"] = "Astral Wand",
            ["BUB-BRO"] = "Blessed Wand",
            ["BUB-ANA"] = "Blessed Wand",
            ["MERCI"] = "Blessed Wand",
            ["CORPUS-ANIMA"] = "Blessed Wand",
            ["PISS-YUK"] = "Grotesque Wand",
            ["ACHOO"] = "Grotesque Wand",
            ["FISH-YUK"] = "Grotesque Wand",
            ["OCULUS-PISS-TEMPEST"] = "Grotesque Wand",
            ["DUB-PISS-YUK"] = "Grotesque Wand",
            ["WHAM-WHAM"] = "Wand of Destruction",
            ["IGNIS-LEGS"] = "Wand of Fire",
            ["IGNIS-TONGUE"] = "Wand of Fire",
            ["IGNIS-BALLS"] = "Wand of Fire",
            ["IGNIS-DOG"] = "Wand of Fire",
            ["ECHO-ME"] = "Wand of Illusions",
            ["POOF-ME"] = "Wand of Illusions",
            ["EYES-BRO"] = "Wand of Illusions",
            ["POOF-BRO"] = "Wand of Illusions",
            ["POOF-ANIMA"] = "Wand of Illusions",
            ["AZUL-BRO"] = "Wand of Illusions",
            ["SHRINK-ANA"] = "Wand of Illusions",
            ["LUX-ANA"] = "Wand of Minor Arcanes",
            ["GRAB-ANA"] = "Wand of Minor Arcanes",
            ["TELE-PORT-ANA"] = "Wand of Minor Arcanes",
            ["ANA-PORT-TELE"] = "Wand of Minor Arcanes",
            ["TELE-FLOAT"] = "Wand of Telekinesis",
            ["TELE-BLAST"] = "Wand of Telekinesis",
            ["TELE-LOCK"] = "Wand of Telekinesis",
            ["FLOAT-DOG"] = "Wand of Telekinesis",
            ["VENTO"] = "Wand of Winds",
            ["UP-DOG"] = "Wand of Winds",
            ["TEMPEST"] = "Wand of Winds",
        };

    private static readonly HashSet<string> StarterVoiceSpells =
        new(StringComparer.Ordinal) { "VENTO", "UP-DOG", "TEMPEST" };

    private static readonly HashSet<string> UnlockedVoiceSpells =
        new(StringComparer.Ordinal) { "VENTO", "UP-DOG", "TEMPEST" };

    private static readonly List<string> PendingServerItems = new();

    /// <summary>
    /// True once the AP "Hub Key" item has been applied. The Harmony patch on
    /// GameManager.SetUnlockedHubKey keeps the basement unlocked afterwards.
    /// </summary>
    public static bool HubKeyUnlocked { get; private set; }

    /// <summary>
    /// True unless the user explicitly disabled the Archipelago randomizer in
    /// the F8 panel. When disabled the game should behave like vanilla.
    /// </summary>
    public static bool IsArchipelagoEnabled =>
        YapyapArchipelagoPlugin.Instance == null || YapyapArchipelagoPlugin.Instance.ArchipelagoEnabled;

    private static bool IsTeammateRole =>
        YapyapArchipelagoPlugin.Instance != null &&
        YapyapArchipelagoPlugin.Instance.Role == ArchipelagoRole.Teammate;

    // ---- Multi-goal state ----
    public const int GoalBlueOrbs = 0;
    public const int GoalSurviveNights = 1;
    public const int GoalVandalismScore = 2;
    public const int GoalContractMaster = 3;
    public const int GoalFullSpellbook = 4;

    public static int Goal { get; private set; } = -1;
    public static int BlueOrbsRequired { get; private set; }
    public static int NightsRequired { get; private set; }
    public static int ScoreRequired { get; private set; }
    public static int ContractsRequired { get; private set; }

    private static int _blueOrbsCollected;
    private static int _nightsSurvived;
    private static int _vandalismScore;
    private static int _contractsCompleted;
    private static int _baselineScore;
    private static int _baselineNights;
    private static int _baselineContracts;
    private static bool _archipelagoConnected;
    private static bool _sessionActive;
    private static bool _baselinesCaptured;
    private static readonly HashSet<string> _grantedWands =
        new(StringComparer.Ordinal) { "Wand of Winds" };
    private static bool _statusUpdateSent;

    /// <summary>
    /// True only after the Archipelago server has acknowledged the connection
    /// AND the local game is running an authoritative lobby/round
    /// (NetworkServer.active). Prevents save-loaded scores/nights from
    /// immediately satisfying the goal.
    /// </summary>
    public static bool IsSessionActive => _sessionActive;
    public static bool IsArchipelagoConnected => _archipelagoConnected;

    private static readonly FieldInfo AllSpellsField =
        typeof(VoiceSpell).GetField("allSpells", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo SortedSpellsField =
        typeof(VoiceSpell).GetField("sortedSpells", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>
    /// Set the goal and thresholds received in the slot data of the
    /// "Connected" packet.
    /// </summary>
    public static void SetGoalInfo(int goal, int blueOrbsRequired, int nightsRequired, int scoreRequired, int contractsRequired)
    {
        Goal = goal;
        BlueOrbsRequired = blueOrbsRequired;
        NightsRequired = nightsRequired;
        ScoreRequired = scoreRequired;
        ContractsRequired = contractsRequired;
    }

    /// <summary>
    /// Reset all goal counters, baselines, and session state. Called on
    /// disconnect, on a new connection, and when the server announces a new
    /// seed so a previous run can never leak into the next goal check.
    /// </summary>
    public static void ResetGoalState()
    {
        _blueOrbsCollected = 0;
        _nightsSurvived = 0;
        _vandalismScore = 0;
        _contractsCompleted = 0;
        _baselineScore = 0;
        _baselineNights = 0;
        _baselineContracts = 0;
        _baselinesCaptured = false;
        _sessionActive = false;
        _statusUpdateSent = false;
    }

    /// <summary>
    /// Apply a runtime enable/disable toggle. Disabling clears all pending AP
    /// state so the game returns to a clean vanilla run; both directions
    /// refresh the voice spell lists.
    /// </summary>
    public static void OnArchipelagoEnabledChanged(bool enabled)
    {
        ResetGoalState();
        _archipelagoConnected = false;

        if (!enabled)
        {
            PendingServerItems.Clear();
            HubKeyUnlocked = false;
            YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
                "[Mode] Archipelago disabled; voice spells unlocked, check reporting and goals disabled.");
        }

        RefreshVoiceSpellCollections();
    }

    /// <summary>Called (on the main thread) once the Archipelago Connected packet arrives.</summary>
    public static void OnArchipelagoConnected()
    {
        if (!IsArchipelagoEnabled)
        {
            return;
        }

        ResetGoalState();
        _archipelagoConnected = true;
        CaptureBaselinesIfPossible();
        TryActivateSession();
        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            "[Goal] Archipelago connected; waiting for active lobby/round before counting progress.");
    }

    /// <summary>Called when the Archipelago connection closes.</summary>
    public static void OnArchipelagoDisconnected()
    {
        _archipelagoConnected = false;
        ResetGoalState();
        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            "[Goal] Archipelago disconnected; goal counters reset.");
    }

    /// <summary>Called when the server identifies a new seed (RoomInfo).</summary>
    public static void OnNewSeedConnection(string seedName)
    {
        ResetGoalState();
        CaptureBaselinesIfPossible();
        TryActivateSession();
        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Goal] New seed connection '{seedName ?? "?"}'; goal counters reset.");
    }

    /// <summary>
    /// Capture the save's existing score/night/contract values so only progress
    /// earned while connected to this Archipelago run counts toward the goal.
    /// </summary>
    public static void CaptureBaselinesIfPossible()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            return;
        }

        _baselineScore = Math.Max(0, manager.TotalScore);
        int nights = manager.TotalRoundsPlayed > 0
            ? manager.TotalRoundsPlayed
            : manager.CurrentRound;
        _baselineNights = Math.Max(0, nights);

        int completedContracts = CountCompletedContracts();
        if (_contractsCompleted < completedContracts)
        {
            _contractsCompleted = completedContracts;
        }
        _baselineContracts = Math.Max(0, _contractsCompleted);

        if (_vandalismScore < _baselineScore)
        {
            _vandalismScore = _baselineScore;
        }
        if (_nightsSurvived < _baselineNights)
        {
            _nightsSurvived = _baselineNights;
        }

        _baselinesCaptured = true;
        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Goal] Save baselines captured: score={_baselineScore}, nights={_baselineNights}, contracts={_baselineContracts}.");
    }

    private static int CountCompletedContracts()
    {
        try
        {
            DungeonTasks tasks = DungeonTasks.Instance;
            if (tasks == null || tasks.ActiveTasks == null)
            {
                return 0;
            }

            int count = 0;
            foreach (GameplayTask task in tasks.ActiveTasks)
            {
                if (task != null && task.isCompleted)
                {
                    count++;
                }
            }
            return count;
        }
        catch
        {
            return 0;
        }
    }

    private static void TryActivateSession()
    {
        if (_sessionActive || !_archipelagoConnected)
        {
            return;
        }

        GameManager manager = GameManager.Instance;
        if (!NetworkServer.active || manager == null)
        {
            return;
        }

        if (!_baselinesCaptured)
        {
            CaptureBaselinesIfPossible();
        }

        _sessionActive = true;
        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            "[Goal] Session active in lobby/round; counting progress earned during this run.");
    }

    private static int BlueOrbsProgress => Math.Max(0, _blueOrbsCollected);
    private static int NightsProgress => Math.Max(0, _nightsSurvived - _baselineNights);
    private static int ScoreProgress => Math.Max(0, _vandalismScore - _baselineScore);
    private static int ContractsProgress => Math.Max(0, _contractsCompleted - _baselineContracts);

    public static void NoteBlueOrbCollected()
    {
        _blueOrbsCollected++;
    }

    public static void SetNightSurvived(int nights)
    {
        if (nights > _nightsSurvived)
        {
            _nightsSurvived = nights;
        }
    }

    public static void SetVandalismScore(int score)
    {
        if (score > _vandalismScore)
        {
            _vandalismScore = score;
        }
    }

    public static void NoteContractCompleted()
    {
        _contractsCompleted++;
    }

    private static bool IsFullSpellbookComplete()
    {
        if (_grantedWands.Count < WandPrefabByName.Count)
        {
            return false;
        }

        foreach (string spell in SpellToWand.Keys)
        {
            if (!UnlockedVoiceSpells.Contains(spell))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when the active goal's threshold has been reached.</summary>
    public static bool IsGoalComplete()
    {
        if (!IsArchipelagoEnabled || IsTeammateRole || Goal < 0)
        {
            return false;
        }

        switch (Goal)
        {
            case GoalBlueOrbs:
                return BlueOrbsProgress >= BlueOrbsRequired;
            case GoalSurviveNights:
                return NightsProgress >= NightsRequired;
            case GoalVandalismScore:
                return ScoreProgress >= ScoreRequired;
            case GoalContractMaster:
                return ContractsProgress >= ContractsRequired;
            case GoalFullSpellbook:
                return IsFullSpellbookComplete();
            default:
                return false;
        }
    }

    /// <summary>
    /// Check the active goal and send the StatusUpdate packet once the
    /// goal condition is met.
    /// </summary>
    public static void UpdateGoalProgress()
    {
        if (!IsArchipelagoEnabled)
        {
            return;
        }

        TryActivateSession();

        if (!_sessionActive || _statusUpdateSent)
        {
            return;
        }

        ArchipelagoClient client = YapyapArchipelagoPlugin.Instance?.Client;
        if (client == null || client.IsTeammate)
        {
            return;
        }

        if (IsGoalComplete())
        {
            _statusUpdateSent = true;
            client.SendStatusUpdate();
        }
    }

    /// <summary>Human readable progress text for the F8 UI overlay.</summary>
    public static string GetGoalProgressText()
    {
        if (!IsArchipelagoEnabled || Goal < 0)
        {
            return null;
        }

        switch (Goal)
        {
            case GoalBlueOrbs:
                return $"Goal: Blue Glowing Orbs  {BlueOrbsProgress}/{BlueOrbsRequired}";
            case GoalSurviveNights:
                return $"Goal: Survive Nights  {NightsProgress}/{NightsRequired}";
            case GoalVandalismScore:
                return $"Goal: Vandalism Score  {ScoreProgress}/{ScoreRequired}";
            case GoalContractMaster:
                return $"Goal: Contract Master  {ContractsProgress}/{ContractsRequired}";
            case GoalFullSpellbook:
            {
                int unlockedSpells = 0;
                foreach (string spell in SpellToWand.Keys)
                {
                    if (UnlockedVoiceSpells.Contains(spell))
                    {
                        unlockedSpells++;
                    }
                }

                return "Goal: Full Wand/Spellbook  " +
                       $"wands {_grantedWands.Count}/{WandPrefabByName.Count}, " +
                       $"spells {unlockedSpells}/{SpellToWand.Count}";
            }
            default:
                return null;
        }
    }

    public static bool IsApVoiceSpell(string spellName)
    {
        return !string.IsNullOrEmpty(spellName) && SpellToWand.ContainsKey(spellName);
    }

    public static bool IsVoiceSpellAllowed(string spellName)
    {
        if (string.IsNullOrEmpty(spellName))
        {
            return false;
        }

        if (!IsArchipelagoEnabled)
        {
            // Vanilla mode: every voice spell is available.
            return true;
        }

        if (!IsApVoiceSpell(spellName))
        {
            // Non-AP spells (for example SELF-IGNIS, which has no voice command)
            // stay available as part of the base wand kit.
            return true;
        }

        return StarterVoiceSpells.Contains(spellName) || UnlockedVoiceSpells.Contains(spellName);
    }

    public static void ApplyItem(string itemName, int itemId)
    {
        if (string.IsNullOrWhiteSpace(itemName) || !IsArchipelagoEnabled || IsTeammateRole)
        {
            return;
        }

        const string voiceSpellPrefix = "Voice Spell: ";
        if (itemName.StartsWith(voiceSpellPrefix, StringComparison.Ordinal))
        {
            string spellName = itemName.Substring(voiceSpellPrefix.Length).Trim();
            UnlockVoiceSpell(spellName);
            return;
        }

        if (itemName == "Blue Glowing Orb")
        {
            NoteBlueOrbCollected();
            return;
        }

        if (!WandPrefabByName.ContainsKey(itemName) &&
            itemName != "Hub Key" &&
            itemName != "Gold Cache" &&
            itemName != "Quota Boost")
        {
            YapyapArchipelagoPlugin.Instance?.Log.LogDebug(
                $"[Item] No game handler for '{itemName}' (id={itemId}).");
            return;
        }

        if (!NetworkServer.active)
        {
            PendingServerItems.Add(itemName);
            YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
                $"[Item] Queued '{itemName}' until host/server is active.");
            return;
        }

        if (!TryApplyServerItem(itemName, out bool shouldRetry))
        {
            if (shouldRetry)
            {
                PendingServerItems.Add(itemName);
                YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
                    $"[Item] Deferred '{itemName}' until game state is ready.");
            }
        }
    }

    private static bool TryApplyServerItem(string itemName, out bool shouldRetry)
    {
        shouldRetry = false;
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            shouldRetry = true;
            return false;
        }

        if (WandPrefabByName.ContainsKey(itemName))
        {
            Pawn pawn = Pawn.LocalInstance;
            if (pawn == null || pawn.Inventory == null)
            {
                shouldRetry = true;
                return false;
            }

            GrantWand(manager, pawn, itemName);
            return true;
        }

        switch (itemName)
        {
            case "Hub Key":
                if (manager.hubBasementController == null)
                {
                    shouldRetry = true;
                    return false;
                }

                manager.SetUnlockedHubKey(true);
                HubKeyUnlocked = true;
                YapyapArchipelagoPlugin.Instance?.Log.LogInfo("[Item] Unlocked hub basement (Hub Key).");
                return true;

            case "Gold Cache":
                manager.ModifyGold(GoldCacheAmount);
                YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
                    $"[Item] Added {GoldCacheAmount} gold (Gold Cache).");
                return true;

            case "Quota Boost":
                manager.ModifyRoundScore(QuotaBoostAmount);
                YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
                    $"[Item] Added {QuotaBoostAmount} quota score (Quota Boost).");
                return true;

            default:
                return true;
        }
    }

    public static void ProcessPendingItems()
    {
        if (!IsArchipelagoEnabled)
        {
            PendingServerItems.Clear();
            return;
        }

        if (PendingServerItems.Count == 0 || !NetworkServer.active)
        {
            return;
        }

        for (int i = 0; i < PendingServerItems.Count;)
        {
            string itemName = PendingServerItems[i];
            if (TryApplyServerItem(itemName, out bool shouldRetry))
            {
                PendingServerItems.RemoveAt(i);
                continue;
            }

            if (!shouldRetry)
            {
                PendingServerItems.RemoveAt(i);
                continue;
            }

            i++;
        }
    }

    private static void UnlockVoiceSpell(string spellName, bool broadcast = true)
    {
        if (string.IsNullOrWhiteSpace(spellName) || !IsApVoiceSpell(spellName))
        {
            return;
        }

        if (!UnlockedVoiceSpells.Add(spellName))
        {
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
            $"[Item] Unlocked voice spell '{spellName}'.");
        RefreshVoiceSpellCollections();

        if (broadcast && NetworkServer.active)
        {
            CoopSync.BroadcastVoiceSpellUnlock(spellName);
        }
    }

    /// <summary>
    /// Apply a VoiceSpell unlock broadcast from the co-op host. Does not
    /// re-broadcast and never reports location checks on non-host clients.
    /// </summary>
    public static void ApplyRemoteVoiceSpellUnlock(string spellName)
    {
        UnlockVoiceSpell(spellName, broadcast: false);
    }

    /// <summary>Snapshot of unlocked voice spells for late-joining co-op clients.</summary>
    public static List<string> GetUnlockedVoiceSpells()
    {
        return new List<string>(UnlockedVoiceSpells);
    }

    private static void RefreshVoiceSpellCollections()
    {
        foreach (VoiceSpell voiceSpell in Resources.FindObjectsOfTypeAll<VoiceSpell>())
        {
            if (voiceSpell == null || voiceSpell.gameObject == null)
            {
                continue;
            }

            if (!voiceSpell.gameObject.scene.IsValid() || !voiceSpell.gameObject.scene.isLoaded)
            {
                continue;
            }

            try
            {
                voiceSpell.OnPickedUpWandsChanged();
            }
            catch (Exception ex)
            {
                YapyapArchipelagoPlugin.Instance?.Log.LogDebug(
                    $"[VoiceSpell] Refresh failed on '{voiceSpell.name}': {ex.Message}");
            }
        }
    }

    public static void FilterVoiceSpellCollection(VoiceSpell voiceSpell)
    {
        if (voiceSpell == null)
        {
            return;
        }

        FilterSpellList(voiceSpell, AllSpellsField);
        FilterSpellList(voiceSpell, SortedSpellsField);
    }

    private static void FilterSpellList(VoiceSpell voiceSpell, FieldInfo field)
    {
        if (field == null)
        {
            return;
        }

        List<Spell> spells = field.GetValue(voiceSpell) as List<Spell>;
        if (spells == null)
        {
            return;
        }

        for (int i = spells.Count - 1; i >= 0; i--)
        {
            Spell spell = spells[i];
            if (spell == null || !IsVoiceSpellAllowed(spell.SpellName))
            {
                spells.RemoveAt(i);
            }
        }
    }

    private static void GrantWand(GameManager manager, Pawn pawn, string itemName)
    {
        if (!WandPrefabByName.TryGetValue(itemName, out string prefabName))
        {
            return;
        }

        NetworkIdentity prefab = FindWandPrefab(prefabName);
        if (prefab == null)
        {
            YapyapArchipelagoPlugin.Instance?.Log.LogError(
                $"[Item] Could not find network prefab '{prefabName}' for wand '{itemName}'.");
            return;
        }

        Transform pawnTransform = pawn.transform;
        Vector3 spawnPosition = pawnTransform.position +
                                 pawnTransform.forward * 0.5f +
                                 Vector3.up * 0.5f;
        GameObject spawned = GameManager.SpawnNetworkPrefab(
            prefab,
            spawnPosition,
            Quaternion.identity,
            true);
        if (spawned == null)
        {
            YapyapArchipelagoPlugin.Instance?.Log.LogError(
                $"[Item] Failed to spawn wand prefab '{prefabName}'.");
            return;
        }

        NetworkPuppetWandProp wand = spawned.GetComponent<NetworkPuppetWandProp>();
        if (wand != null && pawn.Inventory.ServerTryPickup(wand, -1))
        {
            YapyapArchipelagoPlugin.Instance?.Log.LogInfo(
                $"[Item] Granted wand '{itemName}'.");

            _grantedWands.Add(itemName);
            // Report immediately even if the wand went into a non-main-hand
            // inventory slot (where OnPickedUp hasn't fired yet).
            string pickupCheck = YapYapChecks.WandPickedUp(wand);
            if (!string.IsNullOrEmpty(pickupCheck))
            {
                YapyapArchipelagoPlugin.Report(pickupCheck);
            }
            return;
        }

        YapyapArchipelagoPlugin.Instance?.Log.LogWarning(
            $"[Item] Spawned wand '{itemName}' near player, but inventory was full; pick it up manually.");
    }

    private static NetworkIdentity FindWandPrefab(string prefabName)
    {
        YapNetworkManager manager = null;
        if (Service.Get<YapNetworkManager>(out YapNetworkManager serviceManager))
        {
            manager = serviceManager;
        }

        List<GameObject> prefabs = null;
        if (manager != null && manager.spawnPrefabs != null)
        {
            prefabs = manager.spawnPrefabs;
        }
        else if (NetworkManager.singleton != null && NetworkManager.singleton.spawnPrefabs != null)
        {
            prefabs = NetworkManager.singleton.spawnPrefabs;
        }

        if (prefabs != null)
        {
            foreach (GameObject prefabObject in prefabs)
            {
                if (prefabObject == null)
                {
                    continue;
                }

                if (!NameMatchesPrefab(prefabObject.name, prefabName))
                {
                    continue;
                }

                NetworkIdentity identity = prefabObject.GetComponent<NetworkIdentity>();
                if (identity != null && prefabObject.GetComponent<NetworkPuppetWandProp>() != null)
                {
                    return identity;
                }
            }
        }

        foreach (NetworkPuppetWandProp wand in Resources.FindObjectsOfTypeAll<NetworkPuppetWandProp>())
        {
            if (wand == null || wand.gameObject == null)
            {
                continue;
            }

            if (!NameMatchesPrefab(wand.gameObject.name, prefabName))
            {
                continue;
            }

            NetworkIdentity identity = wand.GetComponent<NetworkIdentity>();
            if (identity != null)
            {
                return identity;
            }
        }

        return null;
    }

    private static bool NameMatchesPrefab(string candidate, string prefabName)
    {
        if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(prefabName))
        {
            return false;
        }

        string trimmed = candidate.Trim();
        return string.Equals(trimmed, prefabName, StringComparison.Ordinal) ||
               trimmed.StartsWith(prefabName + "(", StringComparison.Ordinal) ||
               trimmed.StartsWith(prefabName + " ", StringComparison.Ordinal);
    }
}
