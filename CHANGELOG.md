# Changelog

All notable changes to StashSort. Versions follow [Semantic Versioning](https://semver.org/).

## [0.6.0] - 2027-01-02

### Added

- **Several tags on one container.** Separate them with commas: `RUB, USD` collects roubles and
  dollars, `Meds, Stims` both categories. Any tag kind combines except `Sell`. Each item ranks by the
  part that matches it, so in `Customs, Meds` Customs keys rank as a map tag. An existing tag with a
  comma in it now collects what its known parts name.
- **Route into locked containers.** New pre-sort toggle (off by default) that lets locked cases and
  locked tagged containers receive items. Nothing is taken out of them and they never move. For
  players who lock cases so the vanilla loadout system doesn't swap them for pinned ones.

## [0.5.0] - 2026-12-31

### Added

- **Currency tags.** Tag a container `RUB`, `USD`, `EUR`, `GP` or `BTC` (also `Roubles`, `Dollars`,
  `Euros`, `₽`, `$`, `€`, `GP coins`, `Bitcoin`) and it collects only that money; `BTC` collects
  Physical Bitcoin. Currency tags beat category and `?` tags, so roubles in a `Money` case move to a
  `RUB` case, and bitcoins in a `Barter` case move to a `BTC` case.
- **Reserved area.** "Reserved rows" (new F12 section, off by default) keeps rows at the top or
  bottom of the stash free when you Sort, as a dump area for new loot. Items already there stay
  put, and the pre-sort steps leave them alone, unless "Sort items in reserved area" is on. Stash
  only; opened containers are sorted as before.

### Fixed

- A full tagged container now makes room before it fills: items its tag doesn't match are moved out
  first. Before, matching items found no room, and the cells freed afterwards stayed empty.
- Stackable items routed into tagged containers top up partial stacks there first, as they already
  did for untagged cases, instead of each taking a free cell.

## [0.4.0] - 2026-12-30

### Added

- Cases inside other containers (a Medicine case in a THICC) are now filled by case routing and
  tag routing, at any depth. Untagged ones fill by type, so no tags are needed; tagged ones fill by
  their tag. Nested cases are never moved.

### Changed

- Routing into many cases is faster: each case template is measured once, cases are ordered once
  per step, and a full case is not searched again for items its size or larger.

## [0.3.0] - 2026-12-29

### Changed

- **Requires SPT 5.0.x.** Ported to the IL2CPP client and BepInEx 6. This version does not load on
  SPT 4.1.x; use 0.2.1 there. Features and settings are unchanged. To keep your settings, copy
  `BepInEx/config/com.crow.stashsort.cfg` from your 4.1 install into the 5.0 one.
- Builds against the SP-Tushonka NuGet packages, so compiling no longer needs a game install.
- Key map refreshed for client 1.3.5: 21 more keys and keycards now follow map tags (Customs,
  Streets, Terminal, The Lab, Reserve, Woods, Lighthouse, Interchange). The Health Resort and
  Tarkov City souvenir keys are quest items in 1.3.5 and are no longer keys.

### Added

- **Icebreaker** map tag (`Icebreaker`): collects the four Boreas keycards.

## [0.2.1] - 2026-12-26

### Changed

- The mod's ID is now `com.crow.stashsort` (was `com.stashsort`). Settings move to
  `BepInEx/config/com.crow.stashsort.cfg`; to keep yours, rename the old `com.stashsort.cfg` to that
  name before starting the game.

## [0.2.0] - 2026-12-26

### Added

- **Money routing.** Roubles, dollars, euros and GP coins go to the Money case first, then the
  Simple wallet, then the WZ Wallet. Wallets now default to on and only take money (keycards still
  go to the Keycard holder case).
- **Existing stacks first.** Stackable items routed into cases (money, GP coins, ammo...) first top
  up partial stacks of the same kind already in those cases, fullest stack first, and only take a
  free cell for what's left. If the first matching case is full, the next one is tried.
- **Toolbox (Discord Version)** is routed, on by default: tools, building materials, multitools,
  paracord and the crowbar.
- **"Route into other containers"** (on by default). Containers not on the built-in list, such as
  cases added by other mods, are filled based on what the game says they accept. Quest items
  (hand-in cases), the Documents case and catch-all containers that accept more than 1,000 item
  types (like the Item and Weapon cases) are skipped.
- **Crates category** for unopened loot such as sealed weapon cases and gift boxes, placed before
  Barter. If you saved a custom category order, Crates is added at the end; move it in F12.
  "Crates" also works as a container tag.

### Changed

- Posters now sort with Info instead of Other.

### Upgrading

- If you turned wallets off in 0.1.0, or never changed them, your saved setting stays off. Turn on
  "Route into Simple wallet" and "Route into WZ Wallet" in F12 → StashSort → Pre-sort.

## [0.1.0] - 2026-12-22

First release.

### Added

- **Sort layout.** Sort places items by your category order, with containers on top, a choice of
  fill patterns and optional found-in-raid first. Pinned and locked items never move. If the
  layout can't fit, the game's default sort is used.
- **Category order editor** in F12, with Up/Down buttons.
- **Pre-sort steps** when you click Sort:
  - Route loose items into matching cases, the narrowest case first (the Dogtag case before the
    Lucky Scav Junk box, the Key case first for keys). Each case type has its own toggle.
  - Nest empty backpacks inside larger empty ones (off by default).
  - Merge partial stacks, skipped when UI Fixes already does it.
- **Tagged containers.** Tag a container with a map name (that map's keys), a category word
  (`Meds`, `Ammo`, `Grenades`, `Keys`...) or a `?search`, and Sort fills it first. Duplicate keys
  go to a `Sell` container, else a `Keys` container. Items a retagged container no longer matches
  are moved out.
- **Stash search filter** next to the Sort table tab.
- **Quick move.** Ctrl-click sends an item into an open container window; gear and weapons are
  equipped into an empty matching slot first.
- Compatible with UI Fixes and QuickMoveToContainer.

[0.6.0]: https://github.com/cfarrell987/SPT-StashSort/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/cfarrell987/SPT-StashSort/compare/v.0.4.0...v0.5.0
[0.4.0]: https://github.com/cfarrell987/SPT-StashSort/compare/v0.3.0...v.0.4.0
[0.3.0]: https://github.com/cfarrell987/SPT-StashSort/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/cfarrell987/SPT-StashSort/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/cfarrell987/SPT-StashSort/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/cfarrell987/SPT-StashSort/releases/tag/v0.1.0
