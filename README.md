# Nebulous: Persistent Campaign Save Tools

**Persistent Campaign** allows GMs to run multi-session, persistent campaigns in *Nebulous: Fleet Command*.

**This mod essentially does nothing on its own—it is a tool for GMs and external campaign managers.**

By hooking into the deployment screen, this mod reads an externally prepared save file and injects prior battle damage, expended ammunition, and destroyed modules directly into skirmish/MP lobbies. You control the data carried over by editing the file as needed. If some data is deleted, the fleet falls back to `.fleet` data normally.

## Features & How It Works
This mod is designed to be used alongside a Game Master (GM) or external campaign tool running a campaign:
1. **Background Match Auto-Save:** At the end of a match, the host automatically generates a silent background save to `\Nebulous\Saves\Skirmish`.
2. **External Campaign Processing:** The GM (or campaign manager tool) processes this save as needed and generates a master `PersistentFleet.save` file.
3. **Distribution:** The GM distributes `PersistentFleet.save` to all players before the next game.
4. **Deployment Injection:** When the lobby transitions to the Deployment phase, the mod reads `PersistentFleet.save` and applies the saved state locally to everyone's ships.
5. **Asset Catalog Export (`WarRoomCatalog.json`):** Once all Stock and Steam Workshop mods finish loading (and whenever mods are reloaded), the mod automatically exports a deduplicated, localized asset catalog to `\Nebulous\Saves\WarRoomCatalog.json`. This gives GMs and external campaign tools accurate stats for all loaded Stock and modded **Hulls** (including structure HP and internal sub-parts), **Components** (HP, functioning/damage thresholds, and DC Locker restore capacity), **Munitions** (point cost/division and ammo tags), and **Spaceframes**.

## Installation & Usage
**If you are playing in a campaign, you MUST have this mod enabled, and you MUST have the save file from your GM.**

1. Subscribe to this mod on the Steam Workshop and enable it in-game.
2. Download the `PersistentFleet.save` file provided by your Game Master.
3. Place the file exactly here:  
   `Steam\steamapps\common\Nebulous\Saves\PersistentFleet.save`
4. Join the multiplayer lobby using your `.fleet` file.

*(For GMs / Tool Builders: Launch the game with your campaign's modlist enabled and wait for the Main Menu—your up-to-date `WarRoomCatalog.json` will be generated in `Steam\steamapps\common\Nebulous\Saves\WarRoomCatalog.json`.)*

## Known Limitations
- **Spacecraft & Hangars:** Due to how the engine assigns network IDs to strike craft in multiplayer lobbies, saved hangar states currently cause conflicts. Carriers will retain their hull/component damage and internal ammo reserves, but the strike craft themselves will NOT spawn if `PersistentFleet.save` still has `CraftHangarState` blocks populated. These need to be removed for craft to spawn natively from the `.fleet` file.
- **Mirror Matches:** Bringing the exact same `.fleet` file as your opponent is supported. The mod specifically targets a combination of your Player Name and Ship key to ensure your battle damage doesn't apply to the enemy's identical ship. A consequence of this is that you NEED to keep the same ship key for the mod to function, either by keeping the same ship in the ship editor or by enforcing it manually.

## Steam Workshop Link
**https://steamcommunity.com/sharedfiles/filedetails/?id=3784080964**