"""YAPYAP player options for Archipelago.

These are initial scaffold options. Names/defaults should be aligned with the
final mod/AP protocol before release.
"""

from __future__ import annotations

from dataclasses import dataclass

from Options import (
    Choice,
    DeathLink,
    DefaultOnToggle,
    OptionGroup,
    PerGameCommonOptions,
    Range,
    StartInventoryPool,
    Toggle,
)


class NightsPerQuota(Range):
    """Number of nights (rounds) in one quota session."""

    display_name = "Nights Per Quota"
    range_start = 1
    range_end = 10
    default = 3


class WandShuffle(Toggle):
    """Randomize wand placements and wand unlocks."""

    display_name = "Wand Shuffle"
    default = 1


class VoiceSpellShuffle(Toggle):
    """Randomize voice spell unlocks/commands."""

    display_name = "Voice Spell Shuffle"
    default = 1


class ContractScaling(DefaultOnToggle):
    """Scale contract/task point values with completed quota sessions."""

    display_name = "Contract Score Scaling"
    default = 1


class Goal(Choice):
    """Select the active win condition for the YAPYAP run.

    - option_blue_orbs (0, default): collect N Blue Glowing Orbs.
    - option_survive_nights (1): survive N nights.
    - option_vandalism_score (2): reach N cumulative vandalism score.
    - option_contract_master (3): complete N contracts.
    - option_full_spellbook (4): unlock the full wand/spellbook.
    """

    display_name = "Win Condition"
    option_blue_orbs = 0
    option_survive_nights = 1
    option_vandalism_score = 2
    option_contract_master = 3
    option_full_spellbook = 4
    default = option_blue_orbs


class BlueOrbsRequired(Range):
    """How many Blue Glowing Orbs the blue_orbs goal requires.

    Range 1-50, default 10.
    """

    display_name = "Blue Glowing Orbs Required"
    range_start = 1
    range_end = 50
    default = 10


class NightsRequired(Range):
    """How many nights the survive_nights goal requires.

    Range 1-15, default 5.
    """

    display_name = "Nights Required"
    range_start = 1
    range_end = 15
    default = 5


class ScoreRequired(Range):
    """How much cumulative vandalism score the vandalism_score goal requires.

    Range 500-50000, default 5000.
    """

    display_name = "Vandalism Score Required"
    range_start = 500
    range_end = 50000
    default = 5000


class ContractsRequired(Range):
    """How many contracts the contract_master goal requires.

    Range 1-40, default 10.
    """

    display_name = "Contracts Required"
    range_start = 1
    range_end = 40
    default = 10


@dataclass
class YapYapOptions(PerGameCommonOptions):
    nights_per_quota: NightsPerQuota
    wand_shuffle: WandShuffle
    voice_spell_shuffle: VoiceSpellShuffle
    contract_scaling: ContractScaling
    start_inventory_from_pool: StartInventoryPool
    death_link: DeathLink
    goal: Goal
    blue_orbs_required: BlueOrbsRequired
    nights_required: NightsRequired
    score_required: ScoreRequired
    contracts_required: ContractsRequired


yapyap_option_groups = [
    OptionGroup("Wands & Voice Spells", [WandShuffle, VoiceSpellShuffle]),
    OptionGroup("Contracts & Quota", [NightsPerQuota, ContractScaling]),
]
