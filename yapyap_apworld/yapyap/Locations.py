"""YAPYAP location definitions for Archipelago.

Location families:
- Contracts: completed DungeonTasks / GameplayTaskSO tasks
- Wands: picking up a wand prefab (Wand Pickup: <wand name>)
- Voice Spells: casting a voice spell (Voice Spell Cast: <spell name>)
- Nightly Quotas: reaching the quota for a session (Quota Met: Session N)
"""

from __future__ import annotations

from typing import Dict, NamedTuple, Optional, Set

from BaseClasses import Location


class LocationData(NamedTuple):
    id: Optional[int]
    region: str


class YapYapLocation(Location):
    game: str = "YAPYAP"


BASE_ID = 87500

location_table: Dict[str, LocationData] = {}
_next_id = BASE_ID


def _add_location(name: str, region: str) -> None:
    global _next_id
    location_table[name] = LocationData(_next_id, region)
    _next_id += 1


# Contract location names use the DungeonTasks / GameplayTaskSO asset name.
CONTRACT_LOCATIONS = [
    'Contract: T_BreakPropsWithArcane',
    'Contract: T_BreakPropsWithWind',
    'Contract: T_BrewPotions',
    'Contract: T_BurnBooksScore',
    'Contract: T_BurnThings',
    'Contract: T_ClogToiletsOrSinks',
    'Contract: T_CompletePuzzleBalance',
    'Contract: T_CompletePuzzleOrbs',
    'Contract: T_CompletePuzzlePitch',
    'Contract: T_CompletePuzzleXiLanHua',
    'Contract: T_DecoyAggroNpc',
    'Contract: T_DefaceFillContainers',
    'Contract: T_DefaceNpcs',
    'Contract: T_DefaceThings',
    'Contract: T_DestroyPropsWithSingleSpellTask',
    'Contract: T_DestroyThings',
    'Contract: T_EscapeFromGargoyleTask',
    'Contract: T_ExplodeSlimes',
    'Contract: T_ExtractFrogTask',
    'Contract: T_GuardRemoveHelmet',
    'Contract: T_KillNpcTask',
    'Contract: T_PickupCoinsScore',
    'Contract: T_ScoreFromExplosionPotionTask',
    'Contract: T_ShrinkMonsterTask',
    'Contract: T_SneezeOnMonsters',
    'Contract: T_StashIngredientsTask',
    'Contract: T_TakeOffPaintings',
    'Contract: T_ThrowMonstersOffLevel',
    'Contract: T_ThrowPropsOffLevel',
    'Contract: T_TornadoNpcs',
    'Contract: T_TradeWithCatacombMerchantTask',
    'Contract: T_TurnMonstersIntoFish',
]

for _location_name in CONTRACT_LOCATIONS:
    _add_location(_location_name, "Dungeon")


# (location name, wand display name)
WAND_PICKUPS = [
    ('Wand Pickup: Astral Wand', 'Astral Wand'),
    ('Wand Pickup: Blessed Wand', 'Blessed Wand'),
    ('Wand Pickup: Grotesque Wand', 'Grotesque Wand'),
    ('Wand Pickup: Wand of Destruction', 'Wand of Destruction'),
    ('Wand Pickup: Wand of Fire', 'Wand of Fire'),
    ('Wand Pickup: Wand of Illusions', 'Wand of Illusions'),
    ('Wand Pickup: Wand of Minor Arcanes', 'Wand of Minor Arcanes'),
    ('Wand Pickup: Wand of Telekinesis', 'Wand of Telekinesis'),
    ('Wand Pickup: Wand of Winds', 'Wand of Winds'),
]

for _location_name, _wand_name in WAND_PICKUPS:
    _add_location(_location_name, "Hub")


# (location name, spell display name, parent wand display name)
VOICE_SPELL_CASTS = [
    ('Voice Spell Cast: ASTRAL-EYES', 'ASTRAL-EYES', 'Astral Wand'),
    ('Voice Spell Cast: SWAP', 'SWAP', 'Astral Wand'),
    ('Voice Spell Cast: BLINK', 'BLINK', 'Astral Wand'),
    ('Voice Spell Cast: OFFER', 'OFFER', 'Astral Wand'),
    ('Voice Spell Cast: BUB-BRO', 'BUB-BRO', 'Blessed Wand'),
    ('Voice Spell Cast: BUB-ANA', 'BUB-ANA', 'Blessed Wand'),
    ('Voice Spell Cast: MERCI', 'MERCI', 'Blessed Wand'),
    ('Voice Spell Cast: CORPUS-ANIMA', 'CORPUS-ANIMA', 'Blessed Wand'),
    ('Voice Spell Cast: PISS-YUK', 'PISS-YUK', 'Grotesque Wand'),
    ('Voice Spell Cast: ACHOO', 'ACHOO', 'Grotesque Wand'),
    ('Voice Spell Cast: FISH-YUK', 'FISH-YUK', 'Grotesque Wand'),
    ('Voice Spell Cast: OCULUS-PISS-TEMPEST', 'OCULUS-PISS-TEMPEST', 'Grotesque Wand'),
    ('Voice Spell Cast: DUB-PISS-YUK', 'DUB-PISS-YUK', 'Grotesque Wand'),
    ('Voice Spell Cast: WHAM-WHAM', 'WHAM-WHAM', 'Wand of Destruction'),
    ('Voice Spell Cast: IGNIS-LEGS', 'IGNIS-LEGS', 'Wand of Fire'),
    ('Voice Spell Cast: IGNIS-TONGUE', 'IGNIS-TONGUE', 'Wand of Fire'),
    ('Voice Spell Cast: IGNIS-BALLS', 'IGNIS-BALLS', 'Wand of Fire'),
    ('Voice Spell Cast: IGNIS-DOG', 'IGNIS-DOG', 'Wand of Fire'),
    ('Voice Spell Cast: ECHO-ME', 'ECHO-ME', 'Wand of Illusions'),
    ('Voice Spell Cast: POOF-ME', 'POOF-ME', 'Wand of Illusions'),
    ('Voice Spell Cast: EYES-BRO', 'EYES-BRO', 'Wand of Illusions'),
    ('Voice Spell Cast: POOF-BRO', 'POOF-BRO', 'Wand of Illusions'),
    ('Voice Spell Cast: POOF-ANIMA', 'POOF-ANIMA', 'Wand of Illusions'),
    ('Voice Spell Cast: AZUL-BRO', 'AZUL-BRO', 'Wand of Illusions'),
    ('Voice Spell Cast: SHRINK-ANA', 'SHRINK-ANA', 'Wand of Illusions'),
    ('Voice Spell Cast: LUX-ANA', 'LUX-ANA', 'Wand of Minor Arcanes'),
    ('Voice Spell Cast: GRAB-ANA', 'GRAB-ANA', 'Wand of Minor Arcanes'),
    ('Voice Spell Cast: TELE-PORT-ANA', 'TELE-PORT-ANA', 'Wand of Minor Arcanes'),
    ('Voice Spell Cast: ANA-PORT-TELE', 'ANA-PORT-TELE', 'Wand of Minor Arcanes'),
    ('Voice Spell Cast: TELE-FLOAT', 'TELE-FLOAT', 'Wand of Telekinesis'),
    ('Voice Spell Cast: TELE-BLAST', 'TELE-BLAST', 'Wand of Telekinesis'),
    ('Voice Spell Cast: TELE-LOCK', 'TELE-LOCK', 'Wand of Telekinesis'),
    ('Voice Spell Cast: FLOAT-DOG', 'FLOAT-DOG', 'Wand of Telekinesis'),
    ('Voice Spell Cast: VENTO', 'VENTO', 'Wand of Winds'),
    ('Voice Spell Cast: UP-DOG', 'UP-DOG', 'Wand of Winds'),
    ('Voice Spell Cast: TEMPEST', 'TEMPEST', 'Wand of Winds'),
]

for _location_name, _spell_name, _wand_name in VOICE_SPELL_CASTS:
    _add_location(_location_name, "Dungeon")


QUOTA_LOCATIONS = [
    'Quota Met: Session 1',
    'Quota Met: Session 2',
    'Quota Met: Session 3',
    'Quota Met: Session 4',
    'Quota Met: Session 5',
]

for _location_name in QUOTA_LOCATIONS:
    _add_location(_location_name, "Astral Plane")



POTION_LOCATIONS = ["Drink Potion: PotionEffectHp", "Drink Potion: PotionEffectMaxHp", "Drink Potion: PotionEffectStamina", "Drink Potion: PotionEffectCDR", "Drink Potion: PotionEffectDoubleJump", "Drink Potion: PotionEffectLight", "Drink Potion: PotionEffectStatus", "Drink Potion: PotionEffectRandomStatus"]
for _n in POTION_LOCATIONS: _add_location(_n, "Dungeon")
ORB_PICKUP_LOCATIONS = [f"Blue Orb Collected: #{i}" for i in range(1, 11)]
for _n in ORB_PICKUP_LOCATIONS: _add_location(_n, "Dungeon")

location_name_groups: Dict[str, Set[str]] = {
    "Contracts": set(CONTRACT_LOCATIONS),
    "Wands": {name for name, _wand in WAND_PICKUPS},
    "Voice Spells": {name for name, _spell, _wand in VOICE_SPELL_CASTS},
    "Nightly Quotas": set(QUOTA_LOCATIONS),
}
