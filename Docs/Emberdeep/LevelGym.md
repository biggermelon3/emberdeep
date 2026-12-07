# Emberdeep level gym: the designer's guide

The level gym is where Emberdeep levels are made and tuned. It is one editor window plus a gym scene that shows the
real board of the level you are editing, rebuilt live as you paint. Levels are assets (`EmberdeepLevelAsset`, one file
per level in `Assets/FireRescue/Levels/`) and the campaign is `Assets/FireRescue/Resources/EmberdeepLevelOrder.asset`.
The data model is in `Docs/Emberdeep/LevelData.md`; the level rules and the ten shipped levels are in LoopSpec §8.

Open it with **MetaHackathon > Emberdeep Level Gym**. The first time, it asks to save your open scenes, then opens
`Assets/FireRescue/Scenes/EmberdeepLevelGym.unity` (a tool scene, not in the build) and frames the board from the
seated player's eye.

## What you see

**The Scene view** shows the level as the fireground builds it in Plan:
- the hex tiles with their heights and tile props, the grass, the authored trees (starting fires glow), the cabins;
- the sheep where Plan puts them, and the weathervane on a windy level;
- a sun at the level's hour.

On top of that the gym draws:
- the **field lattice** (gold outlines): the core field, which centres the board and sets the sheep lanes;
- with a play-tile brush (`1`-`9`): every other tile in **green** (safe: a play tile there plays like the field) or
  **red** (in the way: the front strip where the tower tray, pump and sheep bank stand, a sheep home's reach, or past the
  board's edge). Red is a warning; nothing is refused;
- the **objects**: sheep homes `S1`, cabin spots, tower hints `T1` (a blue outline round the tile, a post in its middle and
  the 2.1 rain ring), and an arrow out of every cabin's door (its facing);
- the hovered tile under the mouse, in the brush's colour;
- red outlines on problems;
- the fire preview's tint when it is on.

A panel in the Scene view's bottom-left corner shows:
- the current tool and brush;
- the hovered tile: spot, kind, field or border, height, lift in cm, when it catches in the fire preview;
- the hotkeys.

Toolbar buttons: **Seat view** (the seated eye), **Top view** (straight down, orthographic), **Rebuild**,
**Painting ON/off**.

**The window:**
- **Levels** (left): every level asset, the order's first, with its slot number (`–` = not in the order; `*` =
  unsaved). Below the list: a field to load any level asset, and **New** / **Duplicate**.
- The selected level's name, id, file and slot, **Save** and **Ping**.
- Four tabs:
  - **Paint:** tools, the palette, the board generators, overlay toggles.
  - **Settings:** every field of the level.
  - **Test:** Validate, Measure par, the fire preview, Play this level.
  - **Order:** the campaign.
- A stats line at the bottom: trees and starting fires, grass, cabins, sheep, burn limit, field size and tiles, border
  tiles, height range, and the tile mesh's vertices against the 30k budget.

## Making a level, end to end

1. **New.** Type a CAPS name under the level list (e.g. `MISTY HOLLOW`) and press **New**. The id (`misty-hollow`) and
   the file (`Levels/MistyHollow.asset`) follow from it. You get a starter grove: 6 columns, two fires, two sheep, a
   generated border and heights.
   - To start from an existing level, select it and press **Duplicate**.
2. **Size the field.** Settings > Board > Field lattice: columns (max 8) x field lines (half-rows, max 7), then
   **Resize**. It grows or shrinks on the right and at the back. The lattice is centred, so the board slides half a
   column per column changed; homes and cabin spots move with it. Shrinking it keeps every play tile.
3. **Paint the field.** Paint tab, or the hotkeys with the mouse over the Scene view:
   - trees `1`, starting fires `2`, grass `3` / `4`, clearings `5`, cabin tiles `6`, rock `7`, river `8`, lawn `9`;
   - border (scenery) tiles: Shift+`7` / `8` / `9`.
   - Play tiles go on **any** tile, inside the gold lattice or not (2026-12-05): a tree outside it catches, burns and
     takes water like any other. Avoid the red tiles (see above).
   - Cut jagged edges with `X` (erase to border lawn).
   - Turn the cabins with `E` (Turn cabin): click a cabin for one hex side (60°) clockwise, Shift+click back, Ctrl+click
     half a side (30°); or drag from it to aim its door at the mouse. A new cabin faces the player (0°).
4. **Sheep homes.** `S`, then click behind the field. Homes snap to the lanes between columns, on up to three sheep
   lines; the dots show the spots. Ctrl+click places one freely, but the map text then leaves it out. Click a home again
   to remove it. One home is one sheep (at most 9: the bank holds one row).
5. **Border.** Paint tab > **Auto border** lays the border the code levels' rules give:
   - lawn, rocks by hash, the river down the side chosen in Settings > Board, the field's rivers carried to the edge;
   - the jagged outline (notches and juts).
   Then **Auto heights**: noise in the field (one step at most), a bowl round it. Touch up by hand: Shift+7/8/9 paint
   border rock / river / lawn, `H` steps heights, Shift+X removes a tile (a notch).
6. **Fire and pieces** (Settings):
   - fire clocks, start heat, burn limit;
   - wind (blows toward 0° = away from the player), an optional shift;
   - towers, the fan.
   - Paint **tower hints** with `T`: one tile per tower (click anywhere on the tile), where a reasonable player sets it
     in Plan; the tower stands in the tile's middle (tile centres since 2026-12-05). Adding or removing a hint sets the
     tower count.
   - A tower stands on any tile with no tree, cabin or water: a field clearing or grass, lawn or rock, or a border lawn
     or rock tile within two rings of the field (not the front apron, not by the weathervane, not on rim decor in the
     game). Validate names a hint on any other tile, and the Plan-hint check names one the bot would refuse.
   - Pick it **ahead of the fire**: a tile next to a starting fire is red (the tower burns down in the wind-up), one tile
     clear of fire is amber (it rains at the bell on the fires two tiles out). If no such tile exists where the level
     needs a tower, paint a clearing there (brush 5) and move the fires next to it one tile out (that is what TOWER HILL,
     WINDY RIDGE, STONE FORD and EMBERDEEP got, see each asset's Notes), then re-check the lesson and Measure par.
7. **Name, card, lesson, hour, stars, rewards** (Settings). The hour shows on the gym's sun as you drag it.
8. **Test tab:**
   - **Validate** lists problems; click one to frame it.
   - **Run the fire** shows how the fire spreads with nobody playing.
   - **Measure par** plays the bot; **Apply par** takes the suggested one.
9. **Play this level.** Play opens the fireground straight into your level's Plan, on the desktop, at its own hour.
   Stop Play to come back to the gym.
10. **Order tab.** Add the level to the campaign and drag it into place; fix any lesson warnings; **Save order**.
    **Save** the level (Ctrl+S saves it too).

## Editing an existing level

- **Experiment on a Duplicate.** The shipped levels are what the game plays and what the tests check. Duplicate a level,
  try things there, and port what works (or replace the original's file once you are sure).
- **Never rename a shipped id.** The campaign save keeps stars and sheep by id.
- Editing a shipped level on purpose is fine; it changes its fingerprint:
  - wave 2's parity test (`EmberdeepLevelDataTests`) stands down for that level instead of failing;
  - the level gate (`EmberdeepLevelTests`) and the water paths (`EmberdeepUpgradePathTests`) still check it.
  - Run the EditMode tests after.
- The gate tests are written for the shipped campaign of ten levels, EMBERDEEP last. Adding an eleventh level to the
  shipped order means updating them (a programmer's job: `EmberdeepLevelTests.TenStages...`, the pars table in LoopSpec
  §8).

## Controls

Scene view, with **Painting ON** and the mouse over it. The hotkeys are rebindable under Edit > Shortcuts > Emberdeep
Level Gym.

| Do | How |
|---|---|
| Paint the brush | Left-click, or drag over tiles |
| Orbit / look / zoom | Alt+drag / right-drag / scroll (as always) |
| Field tiles | `1` tree, `2` tree on fire, `3` grass, `4` grass on fire, `5` clearing, `6` cabin, `7` rock, `8` river, `9` lawn |
| Border tiles | Shift+`7` rock, Shift+`8` river, Shift+`9` lawn |
| Erase | `X` to border lawn (existing tiles), Shift+`X` remove the tile |
| Objects | `S` sheep home, `C` cabin spot, `T` tower hint (a tile; click to add, click again to remove) |
| Turn a cabin | `E`, then click a cabin tile or spot: 60° clockwise (one hex side), Shift+click back, Ctrl+click 30°. Drag from the cabin to aim its door at the mouse (30° steps; hold Ctrl for free). Any tool: Shift+scroll over a cabin turns it 30°. Exact values: Settings > Cabins |
| Tools | `P` paint, `G` fill, `R` rectangle, `H` height, `V` select a region |
| Fill | Floods the connected tiles like the one clicked (or connected empty spots on the plinth, at most 400) |
| Rectangle | Drag: every spot of those columns and rows (the edges zigzag with the columns) |
| Height | `H`, click +1 step, Shift+click -1; drag steps a run of tiles once each. Any tool: Ctrl+scroll ±1 |
| Copy / paste | `V`, drag a region, Ctrl+C; Ctrl+V pastes with its first corner at the mouse (hold Ctrl to see it) |
| Undo / redo | Ctrl+Z / Ctrl+Y: a whole stroke is one step |
| Stop painting | Esc (first Esc cancels a stroke or a selection) |

## The panels

**Paint.**
- Tools and the palette (the swatch colours are the tiles' own); the objects row has Turn cabin (`E`).
- **Auto border** / **Auto heights**.
- Toggles for the field lattice, height numbers, the objects and the fire preview tint.

**Settings.** Everything on the asset, grouped:
- **Identity:** id, names en / zh, the card chip and icon, lesson, notes.
  - CAPS is applied for you.
  - A zh name the title face lacks glyphs for gets a warning that names the characters.
- **Board:** field lattice and resize, seed (**New** re-rolls the tile props), the Auto border river side.
- **Fire and wind:** tree catch (whole seconds), tree burn, start heat, burn limit; wind direction, strength and shift.
- **Pieces and hints:** towers, fan, the tower hint count (the excavator, the plane and the dig hint are gone, 2026-12-05).
- **Time of day:** own hour (7.5 morning .. 19.4 dusk), or the default schedule at the level's slot.
- **Stars:** par, star 2's max burnt, star 3's min sheep.
- **Rewards:** clear coins, coins per sheep, or "by position".
- **Cabins (facing):** every cabin in the game's order (cabin tiles front line first, then the spots) with its facing in
  degrees, clockwise seen from above (0: the door toward the player). Type a value, or ↺ / ↻ for one hex side; **Find**
  frames it.
- **Map text:** export the field and homes as map text, or import a map. Pasted C# (`Map=new[]{"...",...}`) works.
  Import replaces the field, homes, border and heights.

**Test.**
- **Plays at slot:** the campaign slot Measure par, the fire preview and Play use. It sets the bot's coins and upgrades,
  rewards by position and the default hour. It is the level's own slot unless you pick another, e.g. for a new level
  not in the order yet.
- **Validate** runs after every edit:
  - **errors**, from the asset's own checks: no trees, no fire, burn limit, tile rules, hints that do not match the
    tower count;
  - **warnings**: zh glyphs, a non-CAPS name, a field tile with no field neighbour, homes off the lanes or the board,
    cabin spots on a trunk, Plan hints the bot cannot set, the vertex budget.
  - Click a line to frame it.
- **Measure par:** about 40 bot runs, about a second. It shows:
  - the plain bot;
  - the nine players: median, range, cleared;
  - the pump-only and refill-only water paths at the upgrade level the campaign's coins buy by this slot;
  - the suggested par by the LV2 rule (below), and whether all nine are within it.
  - **Apply par** writes it.
- **Fire preview:** the level's fire from the bell with nobody playing, the burn limit lifted so the whole spread shows.
  - Optionally the hint pieces are set first.
  - Tiles are tinted on the board by catch time and labelled with the second they catch.
  - Scrub or play it; the red tick on the timeline is where the real level is lost.
- **Play this level** (and in Play: **Restart level (with the edits)**, **Stop**).

**Order.** The campaign as a list:
- drag to reorder, `+` adds the selected level, `-` removes;
- each row shows lesson, par, towers, fan;
- **Save order**.
- Checks: empty slots, duplicate ids, every level's errors, and the lesson order. A level that uses towers, wind, grass
  tiles or the fan before the level that teaches it is flagged. So is the palm lesson anywhere but first, and the finale
  lesson anywhere but last.

## Play this level

- **Save first.** The level is saved, then Play opens the fireground in that level's Plan, at the Test tab's slot, at
  the level's own hour.
  - Your editor's saved campaign is untouched: while it plays the game saves to a scratch file, deleted when Play stops.
  - Desktop controls: the mouse aims the water; the bell (or the countdown) starts the fight.
- **Edit while it plays.** Edits made in the gym during Play save to the asset straight away. The game's own **RESTART
  LEVEL**, or **Restart level** in the Test tab, rebuilds the edited level, hour included. Scene view painting works on
  the running board too: the edit shows after the restart.
- **Stop Play** to come back to the gym scene with the board rebuilt.

## Rules of thumb

- **One new thing per level, taught by the board.** Each level brings in one thing (its Lesson) and the board makes it
  matter: a river that parts the fire, a pocket only a tower reaches, wind that pushes the fire at the sheep.
  - Check it plays without the new thing badly and with it well: the gate's `EachLevelsNewThingMatters`, or Measure par
    on a Duplicate with the piece removed.
- **Lesson pieces stay whole.** Hedges, rivers and their fords, rock ridges, cabins, the meadows' runs, the sheep lanes
  and homes, and the tower hint tiles (and the clearings painted for them) are what a level teaches with. Cut and paint
  around them.
- **Reach.** The field is at most 8 columns by 7 field lines. Its back row is about as far as a seated player reaches,
  and hint tiles must stay within the seated reach (the gate checks .74 m; the border tiles behind a 4-row field are
  past it). Do not push play past the back field line.
- **Keep-outs.**
  - Rocks, border river and decor stay clear of the sheep homes (.75) and the weathervane (1.0, behind the trees and
    homes).
  - Cabin spots sit .55+ from trunks.
  - Towers never stand on a river tile.
  - The apron in front of the field is always plain flat lawn: the sheep's bank, the tray, the pump.
- **Heights.**
  - A step is 12 mm; field tiles usually differ by one step at most.
  - Behind the field the border is capped, so a raised tile there will not show.
  - A river is one flat water level at its lowest bank.
  - A height is not only looks: the water arcs over raised tiles and lands short on sunken ones. One sunken starting
    fire took WELL HOLLOW's par from 50 to 25.
- **Jagged edges.**
  - Never cut a starting fire.
  - Never leave a field tile without a field neighbour (Validate warns).
  - Cutting next to a fire can reorder the whole fire.
- **Re-bot after every change.** The fire is knife-edged:
  - STONE FORD's back-left corner tree turned the bot from 29 s into 46 s and made its river worthless;
  - one cut tree cost EMBERDEEP a cabin.
  - Run the fire preview and Measure par after every board change, not just at the end.
- **Clocks.**
  - Tree catch in whole seconds: grass catches on the half second, and ties reorder the fire.
  - Wind shifts off whole and half seconds (e.g. 30.25).
  - The burn limit must be below the tree count.
- **Pars.** The LV2 rule: the largest of
  - ceil5(1.5 x the nine players' median),
  - ceil5(1.15 x the pump-only median),
  - ceil5(1.15 x the refill-only median, from refill level 1),
  - ceil5(the slowest player).
  All nine players finish within it. CLOVER MEADOW (the first level) keeps a generous 35 for a player still learning to aim.
- **zh names need glyphs.** Level names and chips print in ZCOOL XiaoWei, which is cut to the hanzi the game uses. A
  new zh name needs (`LevelData.md`, Localization):
  - a `NAME<TAB>中文` row in `Assets/FireRescue/Localization/Translations.tsv`;
  - the string tables rebuilt;
  - the font cut rebuilt when it has new hanzi.
  Until then the missing ones show in the fallback face. The Settings warning names them.
- **Tile mesh budget.** 30k vertices (the shipped levels are 16.5-26.7k). The stats line shows it.
- **Cabins.** The game shows the art kit's cabin at .7 of its modelled size (2026-12-06), so it sits inside its hex.
  Its facing is looks only: the fire, the water and the towers read only where it stands, so turning a cabin never moves
  a par. Turn it to face something (a lane, the river), or leave it facing the player.

## For programmers

The gym lives in the editor assembly `FireRescue.LevelTools`, `Assets/FireRescue/Editor/LevelTools/`:

| File | What it holds |
|---|---|
| `EmberdeepLevelGym.cs` | The window: menu, level list, stats |
| `EmberdeepLevelGym.Scene.cs` | Scene view tools, overlays, shortcuts |
| `EmberdeepLevelGym.Panels.cs` | The four tabs |
| `EmberdeepGymEdit.cs` | Every edit on an asset, without UI, with Undo; the checks |
| `EmberdeepGymPreview.cs` | The gym scene and its live board |
| `EmberdeepGymFire.cs` | The headless fire preview |
| `EmberdeepGymPlay.cs` | Play this level |

Runtime hooks:
- `EmberdeepSession.PlaytestLevel` / `PlaytestStage` / `EndPlaytest`;
- `FireRun.StartPlaytest`;
- `EmberdeepDaylight` reads the played level's hour (`Run.StageLevel`).

Tests: `Tests/EditMode/EmberdeepLevelGymTests.cs`; cabin facing and size in `EmberdeepCabinTests.cs` (EditMode) and
`EmberdeepCabinPlayTests.cs` (PlayMode).
