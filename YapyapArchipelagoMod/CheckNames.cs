using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using YAPYAP;

namespace YapyapArchipelagoMod;

/// <summary>
/// Central location-name builders. Keep these names in sync with the Python
/// world's Locations.py location_table.
/// </summary>
public static class YapYapChecks
{
    private static readonly Dictionary<string, string> PrefabToWand =
        new(StringComparer.Ordinal)
        {
            ["PropWandOfAstral"] = "Astral Wand",
            ["PropWandOfBlessed"] = "Blessed Wand",
            ["PropWandOfGrotesque"] = "Grotesque Wand",
            ["PropWandOfDestruction"] = "Wand of Destruction",
            ["PropWandOfFire"] = "Wand of Fire",
            ["PropWandOfIllusions"] = "Wand of Illusions",
            ["PropWandOfMinorArcanes"] = "Wand of Minor Arcanes",
            ["PropWandOfTelekinesis"] = "Wand of Telekinesis",
            ["PropWandOfBasics"] = "Wand of Winds",
        };

    private static string StripCloneSuffix(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
        {
            return objectName;
        }

        string name = objectName.Trim();
        int cloneIndex = name.IndexOf("(Clone)", StringComparison.Ordinal);
        if (cloneIndex >= 0)
        {
            name = name.Substring(0, cloneIndex).Trim();
        }

        int instanceIndex = name.IndexOf(" [connId=", StringComparison.Ordinal);
        if (instanceIndex >= 0)
        {
            name = name.Substring(0, instanceIndex).Trim();
        }

        return name;
    }

    public static string ResolveWandPrefabName(NetworkPuppetWandProp wand)
    {
        if (wand == null)
        {
            return null;
        }

        string prefabName = null;
        GameManager manager = GameManager.Instance;
        if (manager != null && wand.NetworkIdentity != null &&
            manager.TryGetNetworkPrefabFromAssetId(wand.NetworkIdentity.assetId, out NetworkIdentity prefab) &&
            prefab != null)
        {
            prefabName = prefab.gameObject != null ? prefab.gameObject.name : null;
        }

        if (string.IsNullOrEmpty(prefabName) && wand.gameObject != null)
        {
            prefabName = wand.gameObject.name;
        }

        return StripCloneSuffix(prefabName);
    }

    public static string WandDisplayName(NetworkPuppetWandProp wand)
    {
        string prefabName = ResolveWandPrefabName(wand);
        if (!string.IsNullOrEmpty(prefabName) &&
            PrefabToWand.TryGetValue(prefabName, out string displayName))
        {
            return displayName;
        }

        // Fallback for renamed instances: match the first attached spell name
        // against the known wand catalog.
        if (wand != null && wand.Spell != null)
        {
            VoiceSpell voiceSpell = wand.Spell as VoiceSpell;
            if (voiceSpell != null)
            {
                foreach (Spell spell in voiceSpell.GetComponentsInChildren<Spell>(true))
                {
                    if (spell == null || string.IsNullOrWhiteSpace(spell.SpellName))
                    {
                        continue;
                    }

                    if (GameBridge.SpellToWand.TryGetValue(spell.SpellName, out string wandName))
                    {
                        return wandName;
                    }
                }
            }
        }

        return null;
    }

    public static string WandPickedUp(NetworkPuppetWandProp wand)
    {
        string wandName = WandDisplayName(wand);
        return string.IsNullOrEmpty(wandName) ? null : $"Wand Pickup: {wandName}";
    }

    public static string BookPageUnlocked(BookPageRuntime page)
    {
        if (page?.PageData?.AssociatedWand == null)
        {
            return null;
        }

        return WandPickedUp(page.PageData.AssociatedWand);
    }

    public static string VoiceSpellCast(Spell spell)
    {
        if (spell == null || string.IsNullOrWhiteSpace(spell.SpellName))
        {
            return null;
        }

        string name = spell.SpellName.Trim();
        return GameBridge.IsApVoiceSpell(name) ? $"Voice Spell Cast: {name}" : null;
    }

    public static string ContractCompleted(GameplayTask task)
    {
        GameplayTaskSO source = task?.SourceSO;
        if (source == null || string.IsNullOrWhiteSpace(source.name))
        {
            return null;
        }

        return $"Contract: {source.name}";
    }

    public static string QuotaMet(GameManager manager)
    {
        int session = (manager != null ? manager.QuotaSessionsCompleted : 0) + 1;
        return session >= 1 && session <= 5
            ? $"Quota Met: Session {session}"
            : null;
    }
}
