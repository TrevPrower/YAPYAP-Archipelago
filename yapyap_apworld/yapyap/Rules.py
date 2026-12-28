"""YAPYAP access rules and completion conditions for Archipelago."""

from __future__ import annotations

from typing import Callable, Dict

from BaseClasses import CollectionState, MultiWorld
from worlds.generic.Rules import set_rule

from .Items import (
    BLUE_GLOWING_ORB,
    EVENT_QUOTA_MET,
    STARTER_VOICE_SPELLS,
    STARTER_WAND,
    VOICE_SPELL_ITEMS,
    WAND_ITEMS,
    blue_orb_item_count,
)
from .Locations import (
    CONTRACT_LOCATIONS,
    QUOTA_LOCATIONS,
    VOICE_SPELL_CASTS,
    WAND_PICKUPS,
)
from .Options import YapYapOptions

ALL_WANDS = tuple(name for name, _prefab in WAND_ITEMS)
ARCANE_WANDS = ("Astral Wand", "Wand of Minor Arcanes")
ARCANE_SPELLS = (
    "ASTRAL-EYES",
    "SWAP",
    "BLINK",
    "OFFER",
    "LUX-ANA",
    "GRAB-ANA",
    "TELE-PORT-ANA",
    "ANA-PORT-TELE",
)
FIRE_SPELLS = ("IGNIS-LEGS", "IGNIS-TONGUE", "IGNIS-BALLS", "IGNIS-DOG")


def _has_wand(state: CollectionState, player: int, wand_name: str) -> bool:
    """The Wand of Winds is the player's starting wand and always available."""
    return wand_name == STARTER_WAND or state.has(wand_name, player)


def _has_voice_spell(state: CollectionState, player: int, spell_name: str) -> bool:
    """Starter voice spells are castable from the starting wand immediately."""
    if spell_name in STARTER_VOICE_SPELLS:
        return True
    item_name = f"Voice Spell: {spell_name}"
    return item_name in VOICE_SPELL_ITEMS and state.has(item_name, player)


def _wand_count(state: CollectionState, player: int) -> int:
    """Number of distinct wands owned, counting the starting Wand of Winds."""
    owned_items = sum(
        1 for wand_name in ALL_WANDS
        if wand_name != STARTER_WAND and state.has(wand_name, player)
    )
    return 1 + owned_items


def _any_wand(state: CollectionState, player: int, wands: tuple[str, ...]) -> bool:
    return any(_has_wand(state, player, wand_name) for wand_name in wands)


def _any_voice_spell(
    state: CollectionState, player: int, spells: tuple[str, ...]
) -> bool:
    return any(_has_voice_spell(state, player, spell_name) for spell_name in spells)


def _can_use_spell(
    state: CollectionState, player: int, spell_name: str, wand_name: str
) -> bool:
    return _has_wand(state, player, wand_name) and _has_voice_spell(
        state, player, spell_name
    )


def _contract_requires_arcane(state: CollectionState, player: int) -> bool:
    return _any_wand(state, player, ARCANE_WANDS) and _any_voice_spell(
        state, player, ARCANE_SPELLS
    )


def _contract_requires_fire(state: CollectionState, player: int) -> bool:
    return _has_wand(state, player, "Wand of Fire") and _any_voice_spell(
        state, player, FIRE_SPELLS
    )


def _contract_requires_spell(
    spell_name: str, wand_name: str
) -> Callable[[CollectionState, int], bool]:
    def rule(state: CollectionState, player: int) -> bool:
        return _can_use_spell(state, player, spell_name, wand_name)

    return rule


# Specific contracts that require particular wands/spells. All other contracts
# are completable with the starting wand and base game movement.
CONTRACT_RULES: Dict[str, Callable[[CollectionState, int], bool]] = {
    "Contract: T_BreakPropsWithArcane": _contract_requires_arcane,
    "Contract: T_BurnBooksScore": _contract_requires_fire,
    "Contract: T_BurnThings": _contract_requires_fire,
    "Contract: T_ShrinkMonsterTask": _contract_requires_spell(
        "SHRINK-ANA", "Wand of Illusions"
    ),
    "Contract: T_SneezeOnMonsters": _contract_requires_spell(
        "ACHOO", "Grotesque Wand"
    ),
    "Contract: T_TradeWithCatacombMerchantTask": _contract_requires_spell(
        "OFFER", "Astral Wand"
    ),
    "Contract: T_TurnMonstersIntoFish": _contract_requires_spell(
        "FISH-YUK", "Grotesque Wand"
    ),
}


def _can_finish_quota_session(
    state: CollectionState, player: int, session: int
) -> bool:
    """Progressive requirement for reaching later nightly quotas."""
    if session <= 1:
        return True
    return state.has("Hub Key", player) and _wand_count(state, player) >= session



def set_goal_completion_condition(
    multiworld: MultiWorld,
    player: int,
    options: YapYapOptions,
) -> Callable[[CollectionState], bool]:
    """Build the completion condition for the active goal.

    The blue_orbs goal is item-based (state.has on Blue Glowing Orb items).
    The survive_nights and contract_master goals are approximated from the
    corresponding quota/contract locations; the vandalism_score goal has no
    item-based representation in the AP world and falls back to the quota
    victory. The full_spellbook goal requires all wand and voice spell
    items to be collected.
    """
    goal = options.goal.value

    if goal == 0:
        # Cap the requirement to what the item pool can supply.
        required = blue_orb_item_count(options.blue_orbs_required.value)

        def blue_orbs_condition(state: CollectionState) -> bool:
            return state.has(BLUE_GLOWING_ORB, player, required)

        return blue_orbs_condition

    if goal == 4:
        wand_items = list(ALL_WANDS)
        spell_items = list(VOICE_SPELL_ITEMS)

        def full_spellbook_condition(state: CollectionState) -> bool:
            return state.has_all(wand_items, player) and state.has_all(spell_items, player)

        return full_spellbook_condition

    # vandalism_score (goal 2) and legacy quota victory fallback.
    def quota_victory_condition(state: CollectionState) -> bool:
        return state.has(EVENT_QUOTA_MET, player)

    return quota_victory_condition


def set_rules(
    multiworld: MultiWorld,
    player: int,
    options: YapYapOptions,
) -> None:
    """Install access rules for every location and the victory event."""
    # Contracts.
    for location_name in CONTRACT_LOCATIONS:
        if location_name not in {l.name for l in multiworld.get_locations(player)}: continue
        location = multiworld.get_location(location_name, player)
        contract_rule = CONTRACT_RULES.get(location_name)
        if contract_rule is not None:
            set_rule(
                location,
                lambda state, rule=contract_rule: rule(state, player),
            )

    # Wand pickups: AP wand items spawn the wand and trigger its pickup check.
    # Wand of Winds is the starter wand and is accessible immediately.
    for location_name, wand_name in WAND_PICKUPS:
        if wand_name == STARTER_WAND:
            continue
        if location_name not in {l.name for l in multiworld.get_locations(player)}: continue
        location = multiworld.get_location(location_name, player)
        set_rule(
            location,
            lambda state, wand=wand_name: state.has(wand, player),
        )

    # Voice spell casts: starter spells are immediately available; all others
    # require both the parent wand and the matching Voice Spell item.
    for location_name, spell_name, wand_name in VOICE_SPELL_CASTS:
        if spell_name in STARTER_VOICE_SPELLS:
            continue
        if location_name not in {l.name for l in multiworld.get_locations(player)}: continue
        location = multiworld.get_location(location_name, player)
        set_rule(
            location,
            lambda state, spell=spell_name, wand=wand_name: _can_use_spell(
                state, player, spell, wand
            ),
        )

    # Nightly quota milestones.
    for session, location_name in enumerate(QUOTA_LOCATIONS, start=1):
        if session <= 1:
            continue
        if location_name not in {l.name for l in multiworld.get_locations(player)}: continue
        location = multiworld.get_location(location_name, player)
        set_rule(
            location,
            lambda state, required_session=session: _can_finish_quota_session(
                state, player, required_session
            ),
        )

    # Event location: the player must be able to complete the five quota
    # sessions (hub key + enough wands). This matches Quota Met: Session 5.
    victory = multiworld.get_location(EVENT_QUOTA_MET, player)
    set_rule(
        victory,
        lambda state: _can_finish_quota_session(state, player, len(QUOTA_LOCATIONS)),
    )

    multiworld.completion_condition[player] = set_goal_completion_condition(
        multiworld, player, options
    )
