from __future__ import annotations
from BaseClasses import MultiWorld, Region
from .Items import EVENT_QUOTA_MET
from .Locations import CONTRACT_LOCATIONS, ORB_PICKUP_LOCATIONS, POTION_LOCATIONS, QUOTA_LOCATIONS, VOICE_SPELL_CASTS, WAND_PICKUPS, YapYapLocation, location_table
def create_regions(multiworld: MultiWorld, player: int) -> None:
    opts = multiworld.worlds[player].options
    active = set(CONTRACT_LOCATIONS[:opts.max_contract_checks.value]) | {n for n, _ in WAND_PICKUPS} | {n for n, _, _ in VOICE_SPELL_CASTS[:opts.max_spell_checks.value]} | set(QUOTA_LOCATIONS[:opts.quota_session_checks.value])
    if opts.include_potion_checks.value: active |= set(POTION_LOCATIONS)
    if opts.include_orb_checks.value: active |= set(ORB_PICKUP_LOCATIONS)
    regs = {r: Region(r, player, multiworld) for r in ("Menu", "Hub", "Dungeon", "Astral Plane")}
    multiworld.regions.extend(regs.values())
    regs["Menu"].connect(regs["Hub"], "Enter Hub")
    regs["Hub"].connect(regs["Dungeon"], "Start Night")
    regs["Dungeon"].connect(regs["Astral Plane"], "Complete Nightly Quota")
    for name, data in location_table.items():
        if name in active:
            p = regs[data.region]
            p.locations.append(YapYapLocation(player, name, data.id, p))
    v = YapYapLocation(player, EVENT_QUOTA_MET, None, regs["Astral Plane"])
    v.place_locked_item(multiworld.worlds[player].create_event(EVENT_QUOTA_MET))
    regs["Astral Plane"].locations.append(v)
