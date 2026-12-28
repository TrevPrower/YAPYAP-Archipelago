"""YAPYAP item definitions for Archipelago.

Items are generated from the game's wand prefabs, attached voice spells,
and gameplay rewards/filler values:
- Wands: NetworkPuppetWandProp prefabs (localised names PROP_WAND_*_NAME)
- Voice spells: SpellData voiceCommandKey entries attached to named wands
- Hub Key: unlocks the hub basement/potion room
- Filler: Gold Cache, Quota Boost
"""

from __future__ import annotations

from typing import Dict, NamedTuple, Optional, Set

from BaseClasses import Item, ItemClassification


class ItemData(NamedTuple):
    id: Optional[int]
    classification: ItemClassification
    count: int = 1


class YapYapItem(Item):
    game: str = "YAPYAP"


# Confirm this does not collide with published worlds before releasing.
BASE_ID = 87000

item_table: Dict[str, ItemData] = {}
_next_id = BASE_ID


def _add_item(name: str, classification: ItemClassification, count: int = 1) -> None:
    global _next_id
    item_table[name] = ItemData(_next_id, classification, count)
    _next_id += 1


# (item display name, Unity prefab asset name)
WAND_ITEMS = [
    ('Astral Wand', 'PropWandOfAstral'),
    ('Blessed Wand', 'PropWandOfBlessed'),
    ('Grotesque Wand', 'PropWandOfGrotesque'),
    ('Wand of Destruction', 'PropWandOfDestruction'),
    ('Wand of Fire', 'PropWandOfFire'),
    ('Wand of Illusions', 'PropWandOfIllusions'),
    ('Wand of Minor Arcanes', 'PropWandOfMinorArcanes'),
    ('Wand of Telekinesis', 'PropWandOfTelekinesis'),
    ('Wand of Winds', 'PropWandOfBasics'),
]

for _wand_name, _prefab_name in WAND_ITEMS:
    _add_item(_wand_name, ItemClassification.progression)


# item name -> wand display name required to cast it
VOICE_SPELL_ITEMS: Dict[str, str] = {
    'Voice Spell: ASTRAL-EYES': 'Astral Wand',
    'Voice Spell: SWAP': 'Astral Wand',
    'Voice Spell: BLINK': 'Astral Wand',
    'Voice Spell: OFFER': 'Astral Wand',
    'Voice Spell: BUB-BRO': 'Blessed Wand',
    'Voice Spell: BUB-ANA': 'Blessed Wand',
    'Voice Spell: MERCI': 'Blessed Wand',
    'Voice Spell: CORPUS-ANIMA': 'Blessed Wand',
    'Voice Spell: PISS-YUK': 'Grotesque Wand',
    'Voice Spell: ACHOO': 'Grotesque Wand',
    'Voice Spell: FISH-YUK': 'Grotesque Wand',
    'Voice Spell: OCULUS-PISS-TEMPEST': 'Grotesque Wand',
    'Voice Spell: DUB-PISS-YUK': 'Grotesque Wand',
    'Voice Spell: WHAM-WHAM': 'Wand of Destruction',
    'Voice Spell: IGNIS-LEGS': 'Wand of Fire',
    'Voice Spell: IGNIS-TONGUE': 'Wand of Fire',
    'Voice Spell: IGNIS-BALLS': 'Wand of Fire',
    'Voice Spell: IGNIS-DOG': 'Wand of Fire',
    'Voice Spell: ECHO-ME': 'Wand of Illusions',
    'Voice Spell: POOF-ME': 'Wand of Illusions',
    'Voice Spell: EYES-BRO': 'Wand of Illusions',
    'Voice Spell: POOF-BRO': 'Wand of Illusions',
    'Voice Spell: POOF-ANIMA': 'Wand of Illusions',
    'Voice Spell: AZUL-BRO': 'Wand of Illusions',
    'Voice Spell: SHRINK-ANA': 'Wand of Illusions',
    'Voice Spell: LUX-ANA': 'Wand of Minor Arcanes',
    'Voice Spell: GRAB-ANA': 'Wand of Minor Arcanes',
    'Voice Spell: TELE-PORT-ANA': 'Wand of Minor Arcanes',
    'Voice Spell: ANA-PORT-TELE': 'Wand of Minor Arcanes',
    'Voice Spell: TELE-FLOAT': 'Wand of Telekinesis',
    'Voice Spell: TELE-BLAST': 'Wand of Telekinesis',
    'Voice Spell: TELE-LOCK': 'Wand of Telekinesis',
    'Voice Spell: FLOAT-DOG': 'Wand of Telekinesis',
    'Voice Spell: VENTO': 'Wand of Winds',
    'Voice Spell: UP-DOG': 'Wand of Winds',
    'Voice Spell: TEMPEST': 'Wand of Winds',
}

# spell display name -> wand display name
SPELL_TO_WAND: Dict[str, str] = {
    'ASTRAL-EYES': 'Astral Wand',
    'SWAP': 'Astral Wand',
    'BLINK': 'Astral Wand',
    'OFFER': 'Astral Wand',
    'BUB-BRO': 'Blessed Wand',
    'BUB-ANA': 'Blessed Wand',
    'MERCI': 'Blessed Wand',
    'CORPUS-ANIMA': 'Blessed Wand',
    'PISS-YUK': 'Grotesque Wand',
    'ACHOO': 'Grotesque Wand',
    'FISH-YUK': 'Grotesque Wand',
    'OCULUS-PISS-TEMPEST': 'Grotesque Wand',
    'DUB-PISS-YUK': 'Grotesque Wand',
    'WHAM-WHAM': 'Wand of Destruction',
    'IGNIS-LEGS': 'Wand of Fire',
    'IGNIS-TONGUE': 'Wand of Fire',
    'IGNIS-BALLS': 'Wand of Fire',
    'IGNIS-DOG': 'Wand of Fire',
    'ECHO-ME': 'Wand of Illusions',
    'POOF-ME': 'Wand of Illusions',
    'EYES-BRO': 'Wand of Illusions',
    'POOF-BRO': 'Wand of Illusions',
    'POOF-ANIMA': 'Wand of Illusions',
    'AZUL-BRO': 'Wand of Illusions',
    'SHRINK-ANA': 'Wand of Illusions',
    'LUX-ANA': 'Wand of Minor Arcanes',
    'GRAB-ANA': 'Wand of Minor Arcanes',
    'TELE-PORT-ANA': 'Wand of Minor Arcanes',
    'ANA-PORT-TELE': 'Wand of Minor Arcanes',
    'TELE-FLOAT': 'Wand of Telekinesis',
    'TELE-BLAST': 'Wand of Telekinesis',
    'TELE-LOCK': 'Wand of Telekinesis',
    'FLOAT-DOG': 'Wand of Telekinesis',
    'VENTO': 'Wand of Winds',
    'UP-DOG': 'Wand of Winds',
    'TEMPEST': 'Wand of Winds',
}

for _spell_item in VOICE_SPELL_ITEMS:
    _add_item(_spell_item, ItemClassification.progression)


_add_item("Hub Key", ItemClassification.progression)
_add_item("Gold Cache", ItemClassification.filler, count=21)
_add_item("Quota Boost", ItemClassification.filler, count=15)

# Blue Glowing Orbs are progression items that satisfy the blue_orbs goal.
# They are only added to the item pool by create_items() when the active
# goal is the blue_orbs goal (see __init__.py).
BLUE_GLOWING_ORB = "Blue Glowing Orb"
_add_item(BLUE_GLOWING_ORB, ItemClassification.progression, count=0)


def blue_orb_item_count(required: int) -> int:
    """Return how many Blue Glowing Orb items the item pool can supply.

    The item pool holds one item per location. The mandatory items are the
    non-filler progression items (wands, voice spells, Hub Key), so at most
    (number of locations - mandatory) Blue Glowing Orbs can be added.
    """
    from .Locations import location_table

    mandatory = sum(
        data.count
        for name, data in item_table.items()
        if name != BLUE_GLOWING_ORB and name not in FILLER_ITEMS
    )
    available = len(location_table) - mandatory
    return min(required, max(available, 0))


# Event items are never placed in the item pool; they are locked on event
# locations in Regions.py.
EVENT_QUOTA_MET = "Nightly Quota Met"
event_item_table: Dict[str, ItemData] = {
    EVENT_QUOTA_MET: ItemData(None, ItemClassification.progression),
}

STARTER_WAND = "Wand of Winds"
STARTER_VOICE_SPELLS = frozenset({"VENTO", "UP-DOG", "TEMPEST"})
FILLER_ITEMS = ("Gold Cache", "Quota Boost")

item_name_groups: Dict[str, Set[str]] = {
    "Wands": {name for name, _prefab in WAND_ITEMS},
    "Voice Spells": set(VOICE_SPELL_ITEMS),
    "Progression": {
        name for name, data in item_table.items()
        if data.classification == ItemClassification.progression
    },
    "Filler": {
        name for name, data in item_table.items()
        if data.classification == ItemClassification.filler
    },
}
