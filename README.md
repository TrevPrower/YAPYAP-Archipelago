# YAPYAP Archipelago Multiworld Randomizer

An unofficial [Archipelago](https://archipelago.gg) integration for **YAPYAP**, shuffling wands, voice spells, potions, and robes into the multiworld pool while turning contracts, nightly quotas, and tower objectives into location checks.

## Features
* **Randomized Progression:** All 9 Wands, 35 Voice Spells, Hub Key, Gold Cache, and Quota Boosts.
* **5 Selectable Goals:** Blue Glowing Orbs, Survive Nights, Vandalism Score, Contract Master, or Full Wand/Spellbook.
* **In-Game Connection UI:** Press **F8** in-game to toggle the Archipelago connection overlay.
* **Quick Toggle & Co-op Roles:** Uncheck **Enable Archipelago Randomizer** for a vanilla run, or switch between **Host / Solo** and **Teammate** roles for co-op.

## Installation
1. **Generator:** Drop `yapyap.apworld` from Releases into your Archipelago `custom_worlds/` folder and generate a seed with `YAPYAP.yaml`.
2. **Client Mod:** Extract `TrevPrower-YAPYAP_Archipelago-0.4.0.zip` into your `YAPYAP/BepInEx/` directory (or install via `r2modman`).
3. **Connect:** Launch YAPYAP, press **F8**, enter your Host, Port, and Slot Name, and click **Connect**.

## Solo vs. Co-op & Toggling AP Off

### Toggling Archipelago Off
Uncheck **Enable Archipelago Randomizer** at the top of the **F8** window to play a normal vanilla run without uninstalling the mod. While unchecked, the mod disconnects from any active Archipelago server, skips auto-connect, allows all voice spells, and disables check reporting and goal victory checks.

### Choosing a Role
Use the two-option role selector in the **F8** window:
* **Host / Solo:** Choose this when playing alone or when you are hosting the lobby. You send location checks and apply all received Archipelago items.
* **Teammate:** Choose this when joining a friend's lobby as a co-op guest. Teammates sync voice spells and logs only, and won't duplicate location checks or apply duplicate items.

The mod also switches automatically: joining someone else's multiplayer lobby as a client selects **Teammate**, and hosting or returning to the menu switches back to **Host / Solo**.

## Playtester Feedback & Bug Reporting

Thanks for testing **YAPYAP Archipelago**! Since this is an early alpha (`v0.4.0`), please open a [GitHub Issue](https://github.com) if you run into any bugs or balance issues.

### What to Test
* [ ] **Platform & Setup:** Does the **F8** connection overlay open and connect cleanly on Windows (and Linux/Steam Deck via Proton)?
* [ ] **Goal Conditions:** Did your selected win condition (`Blue Glowing Orbs`, `Survive Nights`, `Vandalism Score`, `Contract Master`, or `Full Wand/Spellbook`) track progress accurately and trigger victory at the right time?
* [ ] **Checks & Items:** Did contracts, wand pickups, voice spells, potions, and quota sessions send checks properly, and did received items spawn/unlock in-game without issues?
* [ ] **Co-op & Lobby Sync:** If playing multiplayer, did `[AP]` appear on the lobby list, and did non-host teammates receive voice spell unlocks cleanly without duplicating checks?
* [ ] **Seed Pacing & Logic:** Did any check feel impossible to reach with your starting loadout, or did the seed feel too fast/slow?

### How to Report a Bug
If something breaks or a check doesn't fire, please share:
1. **Your OS & Setup:** Windows or Linux/Proton, Solo or Co-op (Host vs. Client).
2. **Your Goal & Settings:** Which win condition and check counts you used in `YAPYAP.yaml`.
3. **Your BepInEx Log:** Attach or paste your `BepInEx/LogOutput.log` file (found inside your `YAPYAP` game folder or `r2modman` profile folder).

## Credits & Acknowledgments
* **Lead Developer & Playtesting:** [TrevPrower](https://github.com)
* **AI Development & Troubleshooting:** Built with [OpenCode](https://opencode.ai) (`deepseek-v4.1-flash-free` and `flint-v1.1-free`) and Google Gemini.
* **Framework:** [Archipelago Multiworld Randomizer](https://archipelago.gg) & [BepInEx](https://github.com).
