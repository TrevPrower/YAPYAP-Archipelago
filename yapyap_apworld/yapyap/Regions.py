"""YAPYAP region graph for Archipelago."""

from __future__ import annotations

from BaseClasses import MultiWorld, Region

from .Items import EVENT_QUOTA_MET
from .Locations import YapYapLocation, location_table


def create_regions(multiworld: MultiWorld, player: int) -> None:
    """Create the base YAPYAP region graph.

    Graph scaffold based on the decompiled flow:
        Menu -> Hub -> Dungeon -> Astral Plane (quota outcome / victory)
    """
    menu = Region("Menu", player, multiworld)
    hub = Region("Hub", player, multiworld)
    dungeon = Region("Dungeon", player, multiworld)
    astral_plane = Region("Astral Plane", player, multiworld)

    regions = [menu, hub, dungeon, astral_plane]
    for region in regions:
        multiworld.regions.append(region)

    menu.connect(hub, "Enter Hub")
    hub.connect(dungeon, "Start Night")
    dungeon.connect(astral_plane, "Complete Nightly Quota")

    # Regular checks.
    for location_name, data in location_table.items():
        parent = multiworld.get_region(data.region, player)
        parent.locations.append(
            YapYapLocation(player, location_name, data.id, parent)
        )

    # Quota completion event location (not part of location_table / id space).
    victory = YapYapLocation(
        player,
        EVENT_QUOTA_MET,
        None,
        astral_plane,
    )
    victory.place_locked_item(
        # Imported lazily to avoid a Regions -> World import cycle.
        multiworld.worlds[player].create_event(EVENT_QUOTA_MET)
    )
    astral_plane.locations.append(victory)
