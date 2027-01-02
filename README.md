# StashSort

A BepInEx client mod for SPT 5.0.x. It makes the stash Sort button produce a layout you choose, can first tidy items into the cases built for them, adds a search filter to the stash grid, and replaces QuickMoveToContainer with a Ctrl-click that still equips gear first.

Nothing sorts automatically. Everything happens when you click Sort (or Ctrl-click an item).

## Requirements

- SPT 5.0.x (BepInEx 6). Version 0.2.1 is the last release for SPT 4.1.x.

## Install

Extract the zip over your SPT root folder so that `BepInEx/plugins/StashSort/StashSort.dll` ends up inside the SPT install. There is no server component.

## Features

**Custom sort.** The Sort button on the stash (or on an opened container) arranges items by a configurable order:

1. Containers (cases) first, if "Containers on top" is on.
2. Categories in your configured order.
3. Within a category: found-in-raid items first (optional), then larger items, then name.

Items fill the grid in the chosen fill pattern: TopDownLeftRight, BottomUpLeftRight, ColumnMajor or LargestFirstPacking. LargestFirstPacking sorts by size first and uses categories only as a tie-break, trading grouping for density.

The "quest-needed items first" ordering from the design spec is not available yet.

**Pre-sort steps.** Before the layout is applied, StashSort can:

- Fill containers you've tagged (see below).
- Route loose items into matching cases in the same grid (meds into a medicine case, ammo into an ammo case, and so on). Each case type has its own toggle; containers not on the list (for example from other mods) are covered by "Route into other containers".
  - Cases inside other containers count too, at any depth: a Medicine case kept in a THICC case fills with meds like one on the grid, without a tag. Backpacks and rigs are searched as well. These cases are never moved. A case on the grid ranks against nested ones by position: by where its outer container sits.
  - The narrowest case wins (the Dogtag case before the Lucky Scav Junk box; the Key case is preferred for keys). Money goes to the Money case, then wallets; wallets only take money.
  - Stackable items (money, GP coins, ammo...) first top up partial stacks of the same kind already in those cases, in that order, and only take a free cell for what is left.
- Nest empty backpacks inside larger empty ones.
- Merge partial stacks.

**Tagged containers.** Give a container a tag in game (right-click, Tag) and StashSort fills it before every sort:

- **A map name** collects that map's keys and keycards. A Documents case tagged `Customs` gathers every Customs key. Tags are matched with case and extra spaces ignored:

  | Map | Tags |
  |---|---|
  | Customs | `Customs` |
  | Factory (day and night) | `Factory`, `Night Factory` |
  | Woods | `Woods` |
  | Shoreline | `Shoreline` |
  | Interchange | `Interchange` |
  | Reserve | `Reserve` |
  | Lighthouse | `Lighthouse` |
  | Streets of Tarkov | `Streets`, `Streets of Tarkov` |
  | The Lab | `Labs`, `Lab`, `The Lab` |
  | Ground Zero | `Ground Zero`, `GZ` |
  | Terminal | `Terminal` |
  | The Labyrinth | `Labyrinth`, `The Labyrinth` |
  | Icebreaker | `Icebreaker` |

  A key that opens doors on several maps (the Factory emergency exit key) belongs to each of them. A few test, unused or unclear keys (car keys, the Machinery key, the Weapon safe key and similar) have no map and are ignored by map tags.
- **A tag starting with `?`** is a search, in the same syntax as the grid search: `?ledx`, `?cat:Keys factory`. The container collects every item whose own name or category matches. A case holding a match is not moved because of what is inside it.
- **A currency** collects that money only, so you can keep one Money case per currency:

  | Tag | Collects |
  |---|---|
  | `RUB`, `Roubles`, `Rubles`, `₽` | Roubles |
  | `USD`, `Dollars`, `$` | Dollars |
  | `EUR`, `Euros`, `€` | Euros |
  | `GP`, `GP coins` | GP coins |
  | `BTC`, `Bitcoin`, `Physical bitcoin` | Physical Bitcoin |

  Case, extra spaces and singular forms (`Rouble`, `Dollar`...) are fine.
- **A category word** collects that category. Case and extra spaces are ignored:

  | Tag | Collects |
  |---|---|
  | `Meds`, `Medical` | Meds |
  | `Stims`, `Injectors` | Stims |
  | `Provisions`, `Food` | Food and drink |
  | `Ammo` | Loose ammo |
  | `Ammo boxes` | Ammo boxes |
  | `Magazines`, `Mags` | Magazines |
  | `Grenades`, `Throwables` | Grenades |
  | `Keys` | All keys and keycards |
  | `Money`, `Cash` | Money |
  | `Info`, `Intel` | Info items and posters |
  | `Barter` | Barter items |
  | `Weapons`, `Guns` | Weapons |
  | `Weapon parts`, `Mods` | Weapon parts |
  | `Plates`, `Armor`, `Rigs`, `Backpacks`, `Headwear`, `Gear`, `Crates`, `Special` | That category |

  `Other` and `Containers` are not tags. **If you already tagged a container with one of these words, it takes part after you update:** it collects that category, and anything else in it is moved out on the next Sort. Rename the tag ("Gear kit", say) to keep it as a plain label.
- **`Sell`** (or `Dupes`, `Duplicates`) collects duplicate keys; see below. **If you already have a container tagged "Sell"**, the next Sort moves everything in it that isn't a duplicate key out. Rename the tag first if you want to keep its contents.
- **Several at once, separated by commas:** `RUB, USD` collects roubles and dollars; `Meds, Stims, ?ledx` collects meds, stims and LEDX. Any of the tags above can be combined except `Sell`, which only works on its own. Parts that aren't tags are ignored, so `Meds, misc` is just `Meds`. **If you already have a tag with a comma in it** ("Keys, spare"), it now collects what its known parts name. Remove the comma to keep it as a plain label.
- **Any other tag** ("Junk", "Gear kit") is ignored, and the container behaves as if untagged.

How tagged containers fill up:

- **Where items come from:** the loose grid, and inside the cases on that grid. Untagged backpacks, rigs and Documents cases are left alone unless "Tagged containers pull from" is set to `AllContainers`. Pinned and locked items never move.
- **Which container wins:** map and currency tags beat category and `?` tags. After that, the container nearest the top-left of the grid wins. An item in a container whose tag matches it stays there unless a better-ranked tag also matches. With a `Keys` case and a `Customs` case, for example, Customs keys go to the Customs case, and any already in the Keys case move over; likewise roubles go to a `RUB` case before a `Money` case. A tag with several parts ranks by the part that matches the item: in `Customs, Meds`, Customs keys rank as a map tag and meds as a category. Items never shuffle between containers of equal rank. `Weapons`/`Guns` tags leave grenades to a `Grenades` tag.
- **What gets moved out:** anything in a tagged container that its tag doesn't match is moved out. That's true for tagged backpacks and rigs too, whatever the pull setting. Say you retag `Customs` to `Interchange`: the Customs keys go to another tagged container that matches them, or else loose onto the grid, where case routing puts them in your Key case or Key tool as usual. Removing a tag, or changing it to an ignored one, leaves the contents where they are. Items are moved out before anything is moved in, so a full tagged container makes room for what belongs there.
- **Stacks:** stackable items (money, ammo...) first top up partial stacks of the same kind in the matching tagged containers, in the order above, and only take a free cell for what is left.
- **Everything else:** tagged containers win over every untagged case and are never moved by the other pre-sort steps. A tagged Documents case takes part even though Documents cases are not routed into otherwise. Tagged containers inside other containers are filled too, at any depth, and are never moved out of them; their contents are checked like any tagged container's.
- **Duplicate keys:** a tagged container keeps one copy of each key. The copy kept is a pinned or locked one if there is one, otherwise the one with the most uses left. Extra copies go to a `Sell` container, else to a `Keys` container. If neither takes them, a copy that was in the tagged container (or in another tagged container whose tag doesn't match it) goes loose onto the grid, where case routing puts it in an untagged Key tool or Key case. A copy that was loose or in an untagged case stays where it is. Copies in a `Keys` container go to `Sell` if there is one, and otherwise stay. This applies to keys and keycards only. A `Sell` container receives nothing but duplicate keys, and moves out anything else.

**Grid search.** A search field on the stash dims items that do not match and highlights containers that hold a match. Matching is a case-insensitive substring of the item name. Prefix a term with `cat:` to filter by category, for example `cat:Meds`. Valid categories:

`Containers`, `Keys`, `Money`, `Info`, `Meds`, `Stims`, `Provisions`, `Ammo`, `AmmoBoxes`, `Magazines`, `Weapons`, `WeaponParts`, `Armor`, `Plates`, `Rigs`, `Backpacks`, `Headwear`, `Gear`, `Crates`, `Barter`, `Special`, `Other`

### Categories

| Category | Item types |
| --- | --- |
| Containers | Cases (simple and lockable containers, item/weapon/money/key/docs cases, etc.) |
| Keys | Keys and keycards |
| Money | Roubles, dollars, euros |
| Info | Info items, maps, posters |
| Meds | Medical items |
| Stims | Stimulators |
| Provisions | Food and drink |
| Ammo | Loose ammo |
| AmmoBoxes | Ammo boxes |
| Magazines | Magazines |
| Weapons | Firearms, knives, throwables (grenades) |
| WeaponParts | Weapon mods and attachments |
| Armor | Body armor |
| Plates | Armor plates |
| Rigs | Tactical vests / chest rigs |
| Backpacks | Backpacks |
| Headwear | Helmets, hats, and head-worn armored gear |
| Gear | Other equipment: headphones, armbands, face and eye wear, etc. |
| Crates | Unopened loot: sealed weapon cases, gift boxes and similar |
| Barter | Barter items |
| Special | Special items (e.g. compass) |
| Other | Anything not listed above |

**Reserved area.** Set "Reserved rows" (F12, Reserved area) to keep that many rows at the top or bottom of the stash free when you Sort. It's a dump area: new items land in the first free cells, so with the rows at the top, loot you move in after a raid (or that a mod auto-accepts from messages) collects there, apart from your sorted stash, where you can see what came in. Opened containers are not affected.

- By default, items already in the reserved rows stay where they are, and the pre-sort steps skip them: they are not routed into cases, merged or filled from, and nothing is routed into a case sitting there. An item that only partly reaches into the rows counts as in them. Move them out yourself when you're done looking.
- Turn on "Sort items in reserved area" to have Sort clear the rows instead: everything in them is sorted into the rest of the stash.
- An item a pre-sort step drops loose on the stash (an item evicted from a tagged container) is never held, even if it lands in the reserved rows: the layout moves it out.
- If the sorted items don't fit in the rows left, Sort falls back to the default sort, as when pinned items leave too little room.

**Quick move.** Ctrl-click sends an item into an open container window, but gear and weapons are equipped into an empty matching slot first.

## Behaviour notes

- Pinned and locked items never move (nor do items held in the reserved area), and locked containers never receive items unless "Route into locked containers" is on. Then locked cases and locked tagged containers are filled like any other, but nothing is ever taken out of them, even items their tag doesn't match. During the pre-sort steps, items that contain pinned or locked items are not moved either.
- If the layout cannot fit every item (for example because pinned items fragment the space), StashSort shows a warning and falls back to the default sort. A partial layout is never applied.
- Unknown item types from other mods are treated as `Other`.
- Pre-sort moves are ordinary inventory moves and are not undone if a later step fails.

## Configuration

Open the BepInEx configuration manager (F12). Changes apply on the next Sort click.

### 1. General

| Option | Default | Description |
|---|---|---|
| Enabled | true | Use StashSort's layout when pressing Sort. When off, vanilla sort runs. |

### 2. Sorting

| Option | Default | Description |
|---|---|---|
| Containers on top | true | Place cases and other containers before everything else. |
| Category order | all categories in the order listed under Grid search | In F12, click Edit and move categories Up or Down. In the .cfg file it is a comma-separated list; unknown names are ignored (and logged), missing ones are appended in default order. |
| Fill pattern | TopDownLeftRight | How sorted items fill the grid. |
| Found-in-raid first | false | Within a category, list found-in-raid items first. |

### 3. Pre-sort

| Option | Default | Description |
|---|---|---|
| Route into tagged containers | true | Before sorting, move items into containers you've tagged with a map name (that map's keys), a currency (`RUB`, `USD`, `EUR`, `GP`, `BTC`), a category word (e.g. `Meds`, `Ammo`, `Grenades`) or a `?search` (e.g. `?cat:Keys factory`), or several of these separated by commas. A `Sell` tag collects duplicate keys. Other tags are ignored. Independent of the case toggles below. |
| Tagged containers pull from | CasesOnly | Where tagged containers may take items from besides the loose grid. `CasesOnly` leaves backpacks, rigs and untagged Documents cases alone; `AllContainers` includes them. |
| Route into cases | true | Before sorting, move loose items into matching cases. Master switch for the per-case toggles below. |
| Route into Medicine case | true | Allow routing loose items into this case type. |
| Route into Ammunition case | true | As above. |
| Route into Grenade case | true | As above. |
| Route into Magazine case | true | As above. |
| Route into Injector case | true | As above. |
| Route into Key tool | true | As above. |
| Route into Keycard holder case | true | As above. |
| Route into Money case | true | As above. |
| Route into Lucky Scav Junk box | true | As above. |
| Route into Ballistic plate case | true | As above. |
| Route into Dogtag case | true | As above. |
| Route into Mr. Holodilnick thermal bag | true | As above. |
| Route into Pistol case | true | As above. |
| Route into Key case | true | As above. |
| Route into Gingy keychain | true | As above. |
| Route into Toolbox (Discord Version) | true | As above. |
| Route into THICC Item case | false | As above. |
| Route into THICC Weapon case | false | As above. |
| Route into Item case | false | As above. |
| Route into Weapons case | false | As above. |
| Route into S I C C organizational pouch | false | As above. |
| Route into Simple wallet | true | As above; money only (keycards go to the Keycard holder case). |
| Route into WZ Wallet | true | As above; money only. |
| Route into Streamer item case | false | As above. |
| Route into other containers | true | Also route into containers not listed above, such as cases added by other mods, by what the game says they accept. Skips quest items (hand-in cases), the Documents case, and catch-all containers whose filters cover more than 1,000 item types (like the Item and Weapon cases). |
| Route into locked containers | false | Let locked cases and locked tagged containers receive items. Nothing is taken out of them and they never move. Useful when you lock cases so the loadout system doesn't swap them. |
| Nest empty bags | false | Put empty backpacks inside larger empty ones. |
| Merge stacks | true | Merge partial stacks before sorting (skipped if UI Fixes already does this). |
| Merge found-in-raid with non-FIR | false | Allow merging stacks that differ in found-in-raid status. |

### 4. Search

| Option | Default | Description |
|---|---|---|
| Enable grid search | true | Add a search filter field to the stash panel. |

### 5. Quick Move

| Option | Default | Description |
|---|---|---|
| Enable quick move | true | Ctrl-click moves into open containers (ignored if QuickMoveToContainer is installed). |
| Use all open containers | true | Consider every open container window as a quick-move target. |

### 6. Reserved area

| Option | Default | Description |
|---|---|---|
| Reserved rows | 0 | Rows of the stash Sort keeps free, as a dump area for new loot (0 = off, up to 50). Stash only. |
| Reserved area position | Top | `Top` or `Bottom` of the stash. Top is where new items usually land. |
| Sort items in reserved area | false | When on, Sort moves items in the reserved rows into the sorted stash. When off, they stay where they are and the pre-sort steps skip them. |

### 9. Debug

| Option | Default | Description |
|---|---|---|
| Log classification | false | Log name, template id and category for each item during a sort. |

## Compatibility

- **UI Fixes.** Supported. When UI Fixes is installed and its "Combine Stacks Before Sorting" is on, UI Fixes does the stack merging and StashSort skips it. Otherwise StashSort merges stacks itself (if "Merge stacks" is on).
- **Pinning and locking.** StashSort respects pins and locks but does not set them. To pin or lock with one key, bind UI Fixes' "Pin Item Shortcut" and "Lock Item Shortcut" in its Item Keybinds section (F12).
- **QuickMoveToContainer.** Remove it. While it is installed, StashSort's quick move turns itself off so the two do not stack.
- **Priority window mode.** The game's setting is respected. StashSort does not override it.

## Building from source

```
dotnet build Client -c Release
dotnet test Tests
```

Needs the .NET 10 SDK. No game install is needed to compile: the game, BepInEx and SPT assemblies come from the SP-Tushonka NuGet feed configured in `nuget.config`.

The key → map table (`Client/Core/KeyMaps.cs`) is generated. Before a release, refresh it from tarkov.dev's map data and SPT's item database:

```
python3 tools/gen-keymaps.py --spt <SPT root>
```

It prints any keys left without a map. Add the real ones to `tools/keymaps-overrides.json` and run it again.

The build writes `dist/BepInEx/plugins/StashSort/StashSort.dll` and packages `StashSort-<version>.zip` at the repo root. A Debug build produces `StashSort-Debug-<version>.zip`, and with `-p:SPTPath=<SPT root>` (or the `SPTPATH` environment variable) also copies the plugin into `<SPT root>/BepInEx/plugins/StashSort/`.

## License

Public domain, under [The Unlicense](LICENSE). Use, change and share it however you like.
