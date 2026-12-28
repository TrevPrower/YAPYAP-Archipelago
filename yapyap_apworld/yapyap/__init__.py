"""YAPYAP Archipelago world package.

Item, location, and logic tables are generated from YAPYAP's decompiled
scriptable objects and named wand prefabs. See Items.py and Locations.py.
"""

from __future__ import annotations

from typing import Dict

from BaseClasses import ItemClassification
from worlds.AutoWorld import World

from .Items import (
    BLUE_GLOWING_ORB,
    blue_orb_item_count,
    FILLER_ITEMS,
    STARTER_VOICE_SPELLS,
    STARTER_WAND,
    YapYapItem,
    event_item_table,
    item_name_groups,
    item_table,
)
from .Locations import (
    YapYapLocation,
    location_name_groups,
    location_table,
)
from .Options import YapYapOptions, yapyap_option_groups
from .Regions import create_regions
from .Rules import set_rules
from .WebWorld import YapYapWebWorld

# Goal option ids -> goal names (mirrors the Goal(Choice) option ids).
GOAL_NAMES = {
    0: "blue_orbs",
    1: "survive_nights",
    2: "vandalism_score",
    3: "contract_master",
    4: "full_spellbook",
}


def is_filler(name: str) -> bool:
    """Return True if the item with this name is filler (Gold Cache/Quota Boost)."""
    return name in FILLER_ITEMS


class YapYapWorld(World):
    """YAPYAP: co-op wizard game with wands, voice spells, contracts, and nightly quotas."""

    game = "YAPYAP"
    options_dataclass = YapYapOptions
    options: YapYapOptions
    option_groups = yapyap_option_groups
    web = YapYapWebWorld()

    item_name_to_id = {
        name: data.id
        for name, data in {**item_table, **event_item_table}.items()
        if data.id is not None
    }
    location_name_to_id = {
        name: data.id
        for name, data in location_table.items()
        if data.id is not None
    }

    item_name_groups = item_name_groups
    location_name_groups = location_name_groups

    def create_item(self, name: str) -> YapYapItem:
        """Create a YAPYAP item by name, including event items."""
        data = item_table.get(name) or event_item_table.get(name)
        if data is None:
            raise KeyError(f"Unknown YAPYAP item: {name!r}")
        return YapYapItem(name, data.classification, data.id, self.player)

    def create_event(self, name: str) -> YapYapItem:
        """Create a YAPYAP event item used by locations with id=None."""
        data = event_item_table.get(name)
        if data is None:
            raise KeyError(f"Unknown YAPYAP event item: {name!r}")
        return YapYapItem(name, data.classification, None, self.player)

    def create_regions(self) -> None:
        create_regions(self.multiworld, self.player)

    def create_items(self) -> None:
        """Populate the item pool.

        The pool contains one entry per randomized location: every wand, every
        attached voice spell, the Hub Key, and filler (Gold Cache / Quota
        Boost). When the active goal is the blue_orbs goal, Blue Glowing Orb
        items are added (replacing filler entries) so the pool contains at
        least blue_orbs_required Blue Glowing Orbs.
        """
        goal = self.options.goal.value
        orb_count = 0
        if goal == 0:
            # Cap the number of Blue Glowing Orbs at the slots left after
            # the mandatory progression items (wands, voice spells, Hub Key).
            orb_count = blue_orb_item_count(self.options.blue_orbs_required.value)

        counts = {
            name: data.count
            for name, data in item_table.items()
            if name != BLUE_GLOWING_ORB
        }

        if orb_count > 0:
            # The item pool must match the number of locations. Replace
            # filler entries with Blue Glowing Orbs where possible.
            filler_total = sum(count for name, count in counts.items() if is_filler(name))
            trim = min(orb_count, filler_total)
            for name in list(counts):
                if trim <= 0:
                    break
                if counts[name] > 0 and is_filler(name):
                    take = min(counts[name], trim)
                    counts[name] -= take
                    trim -= take

        for name, count in counts.items():
            for _ in range(count):
                self.multiworld.itempool.append(self.create_item(name))

        if orb_count > 0:
            for _ in range(orb_count):
                self.multiworld.itempool.append(self.create_item(BLUE_GLOWING_ORB))

        expected = len(self.multiworld.get_unfilled_locations(self.player))
        while len(self.multiworld.itempool) < expected: self.multiworld.itempool.append(self.create_item(self.get_filler_item_name()))
        if len(self.multiworld.itempool) > expected: del self.multiworld.itempool[expected:]
        if len(self.multiworld.itempool) < expected:
            raise ValueError(
                f"YAPYAP item pool has {len(self.multiworld.itempool)} items "
                f"but location table has {expected} locations."
            )

    def set_rules(self) -> None:
        set_rules(self.multiworld, self.player, self.options)

    def get_filler_item_name(self) -> str:
        """Return a filler item name for the item pool."""
        return self.random.choice(FILLER_ITEMS)

    def fill_slot_data(self) -> Dict[str, object]:
        """Send client-relevant option values to the YAPYAP client."""
        return {
            "nights_per_quota": self.options.nights_per_quota.value,
            "wand_shuffle": self.options.wand_shuffle.value,
            "voice_spell_shuffle": self.options.voice_spell_shuffle.value,
            "contract_scaling": self.options.contract_scaling.value,
            "death_link": bool(self.options.death_link.value),
            "goal": self.options.goal.value,
            "blue_orbs_required": self.options.blue_orbs_required.value,
            "nights_required": self.options.nights_required.value,
            "score_required": self.options.score_required.value,
            "contracts_required": self.options.contracts_required.value,
            "starter_wand": STARTER_WAND,
            "starter_voice_spells": sorted(STARTER_VOICE_SPELLS),
        }
