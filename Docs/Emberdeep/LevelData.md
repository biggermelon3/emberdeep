# Emberdeep level data (LEVELDATA, 2026-12-05)

Every Emberdeep level is a ScriptableObject (`EmberdeepLevelAsset`) in `Assets/FireRescue/Levels/`. The game plays them
in the order of `Assets/FireRescue/Resources/EmberdeepLevelOrder.asset` (`EmberdeepLevelOrder`), loaded at runtime from
Resources, so the order and every level it lists go into the build. The 10 code levels were exported to assets and the
code table (`EmberdeepLevels.Stages` as a C# array) is gone. Each level's old code comments are in its `Notes`.

The campaign is saved to disk by level id (`EmberdeepSave`). Spec: LoopSpec §8 (levels), §11b (CONTINUE).

## Position means order only

A level's slot in the order decides three things:

- **order**: the level select's cards and the results' NEXT;
- **unlocks**: the first level is open, and clearing a level opens the next. The SLOT / TOWER upgrades open at the first
  level with towers (`FireRun.TowerStage`);
- **the finale**: winning the last level plays the camp's night finale (`FirePhase.Won`).

Everything else is the level's own: what it teaches (`Lesson`), its name, chip, hour, stars and rewards. Before LEVELDATA,
the palm lesson was stage 0, the Plan spirit's topics were stages 2/3/6, the time of day was a table by stage, and the
names and chips were arrays by stage.

## The asset

| Field | What it is | Read by |
|---|---|---|
| `Id` | Stable key. The save keeps stars and sheep by it. Never reuse or rename a shipped id. | `EmberdeepLevels.IndexOf`, `EmberdeepSave` |
| `NameEn` / `NameZh` | Level name. English in CAPS (the text pass matches it); zh-Hans is optional. | level card, banners (`FireRun.StageName`), `EmberdeepLocalizedText.AddLevelPhrases` |
| `ChipEn` / `ChipZh` / `ChipIcon` | The level card's chip: one CAPS word, its zh, and an icon (`EmberdeepChipIcon`: Drop, Fist, Up, Sheep, Star, Tree). | `FireRescueGame.LevelChip` / `IconMesh` |
| `Lesson` | What the level teaches (`EmberdeepLesson`: Palm, Pump, Tower, Wind, Grass, River, Fan, Flock, Storm, Finale, None). | Palm: `FireRun.IsPalmLesson` (no pieces, the palm demo). Tower / Wind / Fan: the Plan spirit's topic (`EmberdeepPlanSpirit`). Others: information for the gym's order checks. |
| `Notes` | Design notes (the code table's comments for the 10 exported levels). | people |
| `Columns`, `FieldLines` | The field's lattice: columns 0..Columns-1 centred on the board (at most 8); field lines (half-rows) from the front (at most 7). | `EmberdeepLevel.Columns` / `HalfRows`, the board's centring |
| `Tiles` | **The whole board**, one `EmberdeepTileData` per hex: `Column`, `Row` (lattice spot; border spots run negative and past the field), `Kind` (`HexTileKind`), `Field` (play area vs border scenery), `Burning` (a field tree or grass alight at the start), `Height` (steps of `EmberdeepHexBoard.Step`), `Yaw` (a cabin tile's facing, degrees clockwise seen from above; 0 = the kit's own, door toward the player; looks only, 2026-12-06). | `FireRun` (field tiles: trees, grass, cabins, firebreaks), `EmberdeepHexBoard` (every tile) |
| `SheepHomes` | Board x, z of each sheep's home (behind the field, in the lanes between columns). | `FireRun.BuildLevelAnimals`; fords; keep-outs |
| `CabinSpots` | Cabins off the tile grid (board x, z), added after the field's cabin tiles. | `FireRun.BuildProps` |
| `CabinSpotYaws` | Each cabin spot's facing, by index (degrees as a tile's `Yaw`; a missing entry faces 0). The gym keeps it in step with `CabinSpots`. | `EmberdeepLevel.CabinYaws` |
| `Seed` | Decor seed (rim growth, tile props) and the noise for Auto heights. | `EmberdeepTileDecor`, `EmberdeepHexBoard.AutoBoard` |
| `AutoRiverSide` | Auto border only: a river down that side (-1 left, +1 right, 0 none). | `AutoBorder` |
| `TreeCatch`, `TreeBurn`, `StartHeat`, `BurnLimit` | Fire clocks: seconds between tree catches (whole seconds), seconds to char, the starting fires' heat, and the burnt trees that lose. | `FireRun.CatchSeconds` / `BurnPerSecond` / `BurnLimit` |
| `Wind` | `FireWindPlan`: degrees, strength, and an optional shift (time, degrees, strength). Keep shifts off whole and half seconds. | `FireRun.WindPlan` |
| `Towers` | The tray: water towers (one hint each). The excavator and the plane (cut 2026-11-22) lost their fields on 2026-12-05; a level file that still has `Excavators`, `Plane` or `DigHint` keys loads fine and drops them when saved. | `FireRun.PieceSet` |
| `Fan` | The Rain Fan is on. | `FireRun.FanUnlocked` |
| `TowerHints` | Plan hints: one tile per tower (`EmberdeepSpot`: column, row; tile corners before 2026-12-05, whose column and row carried over). The tower stands in the tile's middle; the tile must hold no tree, cabin or water (grass is fine since 2026-12-05 round 3; `FireRun.SpotKind`, `Validate`). The level gate's bot sets the towers there. | `EmberdeepLevelBot.PlaceHints` |
| `Hour` | Time of day in hours (7.5 morning .. 19.4 dusk). Below 0, the level takes the default schedule at its position (`EmberdeepTimeOfDay.StageHours`). | `EmberdeepTimeOfDay.HourFor` (fireground and camp sky) |
| `Par` | The three-star time in seconds. Measure par fills it by the LV2 rule. | `FireRun.ParTime` |
| `Star2MaxBurnt` | Star 2: at most this many trees burnt (0 on every exported level). | `FireRun.CheckOutcome` |
| `MinSheep` | Star 3 also needs this many sheep alive at the clear (0 = off). | `FireRun.CheckOutcome` |
| `ClearCoins`, `SheepCoins` | Coins for the clear and per saved sheep. Below 0: by campaign position (the code levels' curve). Exported with the values the code paid. | `FireRun.ClearReward`, `AnimalReward` |

Stars: 1 for a clear, +1 with burnt ≤ `Star2MaxBurnt`, +1 within `Par` with every cabin standing (and ≥ `MinSheep` sheep
alive when it is set). On the 10 exported levels this is the old `1 + (Burnt==0) + (all cabins && Elapsed<=Par)`.

### The board: explicit data, global rules

The asset stores every tile. The board build (`EmberdeepHexBoard`) adds only these global rules:

- **Lift** = the board's rise front to back (`Ramp`, `BackRise`) + `Height x Step`, rounded to `Quantum`. `Step` = 6 cm
  x `HeightScale` (2.5 today: 12 mm). The scale is global and the steps stay integers.
- **The apron** (in front of the field: the sheep's bank, the tray, the pump) is always flat at 0.
- **Behind the field** the border is no higher than the rise fading out over `BackFall`. This keeps the between-level
  panels clear from the seat, so a raised tile back there is capped.
- **Rivers**: each connected river run is one flat water level, the lowest land beside it. A river tile's own `Height`
  is ignored.
- Derived from positions: a border tile whose centre is off the plinth is a river mouth (river) or a jut (anything
  else); edges; the weathervane's spot (behind the trees and homes); decor slots (border lawn clear of homes and the
  vane); **fords** (sheep lanes crossing river tiles).
- Field tiles are read in the map's order (front line first, left to right). That is the order of `FireRun.Trees`, and
  the fire's catch order depends on it.

The generators the code levels used are kept as tools that write explicit data (`EmberdeepHexBoard.AutoBoard`):

- **Auto border**: lawn on every free spot on the plinth, the field's rivers carried on to the edge, the side river,
  rocks by hash, and the jagged outline (notches and juts).
- **Auto heights**: seeded noise per field tile (at most one step up or down), a bowl round the field for the border, and
  no step of more than one between a field tile and its neighbour.

A map level (`new EmberdeepLevel{Map=...}`: tests, `GeneratedGrid`) still builds through these generators, exactly as
before.

### Map text

The map key in `Runtime/EmberdeepLevels.cs` is now the import/export format.

- `asset.ImportMap(lines, riverSide)` replaces the field and the sheep homes, generates the border and heights the code
  levels would have had, and takes the seed from the map text.
- `asset.MapText(out losses)` writes the field and the homes. Border tiles, heights, cabin spots, the cabins' facing and
  the seed are not in the map text (an import faces every cabin tile the player's way). A home off the lanes is listed
  in `losses` and left out.

The 10 exported levels round-trip to their original map strings exactly.

## Runtime

- `EmberdeepLevels.Stages` is the campaign: each asset's cached `EmberdeepLevel` (`asset.Level`), in order.
  - `EmberdeepLevels.OrderOverride` plays another order (the gym, tests).
  - `Version` / `Invalidate()` rebuild the campaign after an edit. The asset's and the order's `OnValidate` call it;
    code that edits fields must call `asset.Invalidate()`.
  - Lookups: `IndexOf(id)`, `FirstWith(lesson)`, `LessonAt(stage)`.
- `FireRun.StageLevel` is the level at the current stage (the one being played, or the campaign's before `StartStage`).
  `IsPalmLesson`, `StageName`, the rewards and the stars read it.
- Cabins (owner item 5, 2026-12-06): `EmberdeepLevel.Cabins` and `CabinYaws` (cabin tiles' `Yaw` in field order, then
  `CabinSpotYaws`) become `FireRun.Props` with `Prop.Yaw`. The fireground and the gym's preview both build the kit cabin
  with `FireDiorama.CreateCabin` (scale `CabinScale` .7, turned to the yaw; the safety bar and the label stay square to the
  player, at `CabinBarY` / `CabinLabelY`). The facing is looks only: `Fingerprint`, the parity dump, the sim and the bot
  never read it.
- `FireRun.LevelOverride` (per run) plays any level at any slot. This is the gym's Play this level and the bot's
  candidate maps.
- The legacy (non-Emberdeep) FireRescue flow is unchanged: generated field, `FireRun.Names`, the old reward curve.

## Progress on disk (owner item 8)

`EmberdeepSave` writes `Application.persistentDataPath/emberdeep-campaign.json` (JSON of `EmberdeepCampaignState`,
version 1).

- **Contents.** Version; the level the campaign is at (id) and how it was left (`next`: cleared it, `won`: the last level
  won, `at`: open this level); coins, score, rescued, best combo; the GEM / PUMP / REFILL / SLOT / TOWER levels; the palm
  tutorial flag and the learned actions; stars and sheep saved per level id (sheep feed the finale's flock). Unlocks
  follow from the stars.
- **When.** At the campaign's boundaries only (`FireRun.CampaignChanged`):
  - a level laid out in Plan: level select, NEXT, RETRY, a new game;
  - results: cleared, won, lost;
  - a purchase.

  Never mid-fight. A fight left through the pause menu's CAMP comes back after a relaunch as its level in Plan. Saves run
  in Play only, from the session run only (`EmberdeepSession`). The bot and EditMode tests never write.
- **Read.** Once per app launch, by the camp before it builds its menu (`EmberdeepSession.RestoreSaved`), and only into a
  fresh run.
  - The restored run has no board (`FireRun.Restored`). Its Phase is what `EmberdeepSession.ContinueLevel` reads:
    `next` -> Cleared, `won` -> Won, `at` -> Lost ("that level").
  - CONTINUE then shows. The fireground's `ResumeRun` opens the level select on the level C1 picks, laid out in Plan.
  - The camp's sky shows the saved level's hour.
- **NEW GAME** (`EmberdeepSession.StartOver`) deletes the file. ember-tutorials' lesson reset (`PressNewGame`) is
  unchanged.
- **Bad files.** A missing, unreadable or newer-version file is no save: the camp shows NEW GAME only, with a warning
  in the log and never an exception. A level id the campaign no longer has is dropped. Out-of-range values are
  clamped.
- **Unchanged.** Settings and the hint and tutorial keys stay in PlayerPrefs.
- **Tests.** Tests write to a scratch file (`EmberdeepSave.PathOverride`). The PlayMode suite's `EmberdeepPlayTestDefaults`
  also puts the editor's own file back if anything touched it.
- **Copy.** The camp's quit page says "Progress is saved between levels." (关卡之间会自动保存进度。). It said "Your
  progress won't be saved."

## Localization

- A level's `NameZh` / `ChipZh` take its English phrase over the Translations.tsv row when the locale is zh
  (`EmberdeepLocalizedText.AddLevelPhrases`). Phrases are global, so a chip's zh also renames that word elsewhere
  (TOWER, PUMP and FAN label upgrades too).
- **Glyphs.** Level names and chips are CAPS, so in Chinese they print in ZCOOL XiaoWei.
  `.agents/local/tools/emberdeep-fonts/build_fonts.py` cuts XiaoWei to the hanzi of Translations.tsv's zh column. Unity
  writes the asset's Chinese as `\uXXXX` escapes, so the script does not read the assets. A new or changed zh name needs:
  1. a `NAME<TAB>中文` row in `Assets/FireRescue/Localization/Translations.tsv`;
  2. `FireRescue.Editor.EmberdeepLocalizationBuilder.BuildTables()` (the string tables);
  3. `python -E -P .agents/local/tools/emberdeep-fonts/build_fonts.py <sources>` (the font cut), only when the name has
     hanzi the column did not have.
- **Validation.**
  - `asset.MissingGlyphs(font)` lists the hanzi a face lacks. Pass the XiaoWei font
    (`Assets/FireRescue/Localization/Fonts/ZCOOLXiaoWei-Regular.ttf`).
  - `EmberdeepLevelDataTests.EveryLevelsChineseTextHasItsGlyphs` checks every level's glyphs and its tsv row.
  - A missing hanzi falls back to Noto Serif SC (GB2312) at runtime: it shows, in the wrong face.

## API for the gym

Runtime (`FireRescue` assembly):

- `EmberdeepLevelAsset`:
  - the level: `ToLevel()` (fresh), `Level` (cached), `Invalidate()`;
  - map text: `ImportMap(lines, riverSide)`, `MapText(out losses)`;
  - generators: `AutoBorder()`, `AutoHeights()`;
  - checks: `Validate()` (a list of problems), `MissingGlyphs(font)`;
  - copy and compare: `CopyFrom(EmberdeepLevel)`, `Fingerprint()`.
- `EmberdeepLevelOrder`: `Levels`, `Default` (the one in Resources), `BuildCampaign()`, `IndexOf(id)`, `Find(id)`,
  `Validate()` (empty slots, duplicate ids, level problems).
- `EmberdeepHexBoard`: `For(level)` (the board), `AutoBoard(level, border, heights)`, `OnPlinth`, `VaneFor`, `Centre`,
  `Neighbours`, `TileAt`, `LiftAt`, `Step` / `HeightScale`.
- `EmberdeepLevels`: `Stages`, `For`, `Count`, `IndexOf`, `FirstWith`, `OrderOverride`, `Invalidate`.
- `EmberdeepSave`: `Write`, `TryRead`, `Delete`, `Exists`, `PathOverride`. `EmberdeepSession`: `Relaunch()`,
  `RestoreSaved()`, `StartOver()`.

Editor only (`FireRescue.LevelTools` assembly, `Assets/FireRescue/Editor/LevelTools/`; the EditMode tests reference it).
Cabin facing in `EmberdeepGymEdit`: `FindCabin`, `Cabins` (the game's order), `YawOf`, `SetCabinYaw`, `TurnCabin`, `AimYaw`
(`TurnStep` 60, `FineStep` 30).

- `EmberdeepLevelTools`:
  - build without Play mode: `BuildBoard(asset)`, `BuildRun(asset, stage)` (a run in Plan; tick it to scrub the fire);
  - the bot: `PlayBot(asset)`, `MeasurePar(asset, stage, coins)`;
  - files: `Save(asset)`, `Save(order)`, `Create(fileName, id, from)`, `AllLevels()`, `Order`, `LevelFolder`.
- `EmberdeepLevelBot` (moved from the tests; namespace `FireRescue`):
  - `Load(stage, level)`, `Play`, `Idle`;
  - `PlayPathSpread` (nine players), `PathRows()` (water paths), `CampaignCoins()`;
  - `MeasurePar(stage, map, coins)`: the LV2 rule, the largest of `ceil5(1.5 x plain median)`,
    `ceil5(1.15 x pump-only median)`, `ceil5(1.15 x refill-only median)` (from REFILL level 1) and `ceil5(slowest plain
    player)`;
  - `Tune`, `Report`.
- No menu items were added: the gym owns its window and menu.

The gym itself (wave 3): **MetaHackathon > Emberdeep Level Gym**, the designer's guide is `Docs/Emberdeep/LevelGym.md`.
Its edits without UI are `EmberdeepGymEdit` (same assembly).

## Proof that nothing changed

- `Tests/EditMode/EmberdeepLevelParity.golden.txt` was dumped from the code levels before the table was deleted. It holds
  every board tile (kind, flags, lift), fords, decor slots, the vane, the sim state at the start, the bot (idle, one
  plain player with coins and score), the nine players, and the full water-path table.
- `EmberdeepLevelDataTests` compares the assets with it:
  - the comparison is exact (floats round-trip);
  - a level edited on purpose since (its `Fingerprint` changed, `EmberdeepLevelParity.fingerprints.txt`) stands down
    with Ignore instead of failing.
- The same tests check that:
  - explicit boards build what the generators build, on the generated grids and odd maps;
  - map text round-trips;
  - Auto border + Auto heights give back an unedited level;
  - Measure par gives every level its par;
  - the order validates.
