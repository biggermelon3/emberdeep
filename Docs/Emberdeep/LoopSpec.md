# Emberdeep loop spec v1 (2026-11-21)

Decided with the owner on 2026-11-21, after a 3-tester playtest. Numbers marked *tune* are starting values for
device tests on Quest 2 and PICO 4 Ultra. Where this spec conflicts with the older `Docs/Emberdeep/*.json`, this
spec wins.

## 1. Pillars

- **One hand action, done well.** The water hand's open palm aims, and touching its gem with the other hand sprays.
- **Strategy lives on the board:** read the fire (wind, forecast), shape the board (pieces), then put it out.
- **The board is a chessboard.** It lies flat to the real world (a Tilted option exists for heavy headsets, §10), sits
  within reach, and pieces are placed by hand.
- **Simple progression.** No roguelite build system.

## 2. A level, start to end

1. **Plan (time stopped).** The board shows the starting fires, the wind and the forecast (§4.4). Place pieces from
   the tray. The gem is already full. Press Start.
2. **Fight.** Spray, refill, rescue sheep. Towers you haven't placed can still be placed.
3. **End.**
   - Cleared: no burning trees and no sheep on fire.
   - Lost: the charred trees reach the limit.
   - Both get an in-world moment: a banner over the board, a sound sting, the board flaring or darkening. The HUD is
     only secondary.
4. **Between levels.** Coins, then slim upgrades (§7), then the next level.

## 3. Water

### 3.1 The gem is the pool

- One gem on the back of the water hand. It is the only water store and the only water meter: no HUD water bar.
- It is glass with a visible liquid level, and it drains visibly while you spray.
- Empty: it goes dull, a sputter sound plays, and the pump starts to glow.
- All water comes from it. **Removed:** per-spell crystals, the altar basin, and dipping a hand to refill.

### 3.2 Spraying (same action as today)

- The water hand's open palm aims. Any fingertip of the other hand on the gem sprays; lift it to stop.
- Flow is 14/s (today's `MagicFlow`).
- Headset test 3 (2026-11-22), `EmberdeepPalmGesture` (fireground and camp alike):
  - "Open" = openness (1 - four-finger closure) at least .70 to start aiming, and it holds down to .62. That is a relaxed
    hand: it was every finger under 40 deg of bend. A closing hand drops the aim before the grabs (closure .42).
  - The press counts on the first touching frame, with no dwell. The touch area covers the whole back of the hand,
    and the press survives short tracking blinks (.08 s). A tap sprays at least .15 s. The water hand's own fingers
    never press.
- **Not blocked by trees (owner 2026-12-03).** The aim is the point where the palm ray meets the board. On desktop it is
  where the mouse ray meets the board. Trees, sheep and their water spheres never catch the aim. The stream flies to
  that point, and goddess water passes through what stands in its way (`WaterJet.PassesThrough`: magic Foam and the
  Rain Fan; `WaterJet.Bodies`):
  - Every tree a packet flies through takes that packet's water once. The tree's shape is its trunk (r .2) and its
    crown (the view's mesh bounds as an ellipsoid; + .5 of flames while burning). Same for every sheep on the board
    (body r .32 up to .64; up to 1.1 while burning). `EmberdeepPalmAim.Fill`, `FireRun.ApplyPassingWater`.
  - The packet flies on to the board. There its splash waters every tree (column rule, `MagicRadius` .82) and sheep in
    reach that it has not watered on the way (`Impact.Watered`, `FireRun.ApplyWater(..., watered)`). So one packet
    waters each target once.
  - Cabins and towers still stop the water and take it themselves. Burnt and dug trees have nothing to cross. Tools,
    bolts, orbs and the plane keep solid targets. The camp's jet has no bodies, so its fires stay solid.
  - The fan's packets cross the same way, but take the fan's own strength rule (§3.8, `OnFanImpact`).
  - Gone: the 2026-11-22 snap assist (`Pick`/`ArcTarget`, root pass, `PalmAimAssist/Roots/Sheep`) and the 2026-11-28
    first-hit stop (`Cast`, `MagicStop`, the struck tree, `PalmAimSnap`).
  - Balance: a big buff where the arc crosses front crowns on its way to the back rows. The level bot now flies its
    water this way (`EmberdeepLevelBot.Stream`: from the seated reach palm to the board .15 in front of its target).
    Pars and maps are unchanged; the LEVELS session retunes them. Bot time in seconds, old point model -> stream (par):

    | stage | level | point | stream | par |
    |---|---|---|---|---|
    | 0 | CLOVER MEADOW | 19.0 | 18.5 | 35 |
    | 1 | WELL HOLLOW | 31.6 | 28.2 | 60 |
    | 2 | TOWER HILL | 17.7 | 16.6 | 60 |
    | 3 | WINDY RIDGE | 41.9 (4 catches) | 16.7 (1 catch) | 60 |
    | 4 | HAYFIELD | 46.4 (10 catches) | 21.4 (6 catches) | 105 |
    | 5 | EMBERDEEP | 14.6 | 14.0 | 45 |

### 3.3 Passive refill

- Refills only while you are not spraying, starting 1.5 s after you stop. The rate is about 1/3 of normal pumping
  (*tune*).
- What to watch in tests:
  - Testers never pump: the passive rate is too high.
  - Testers always pump the moment the gem is empty: the passive refill doesn't matter, so raise it.
- **REFILL upgrade** (owner 2026-12-03, §7): 3 levels raise the rate 2.5 -> 5 / 7 / 9 per s (first tune; the owner's
  start was 3.5 / 5 / 7) and cut the wait 1.5 -> 1.25 / 1.1 / 1.0 s, at the pump's prices (60 / 140 / 260). Fireground only: the camp tutorial keeps the base
  (`EmberdeepCampPlay` reads the constants). Code: `EmberdeepWaterTuning.Refill*`, `FireRun.PassiveRate`/`PassiveDelay`.
- Design hook: PUMP and REFILL are rival paths for the same gem. The pump is fast but takes a hand and a trip (suits
  palm play); REFILL leaves both hands free (suits the Rain Fan, §3.8). Balance gate: the level bot clears every level
  within par on a pump-only and on a refill-only build at the same coin spend (`EmberdeepUpgradePathTests`).

### 3.4 Pump (active reload)

- One pump beside the player, on the free-hand side, so the natural strike is the free fist while the gem stays in
  view (headset test 2026-11-22: hammering with the water hand turned the gem away). It mirrors with the hand swap.
  The piece tray is always on the board's right (owner's call 2026-11-22). With the default right water hand (since
  2026-12-05) the pump goes left and the tray's front lines up with the board's; with a left water hand it shares the
  pump's side and starts behind it.
  Headset test 3 (2026-11-22): at the default seat its cap is ~30 cm under the eye (was ~42 cm). It follows half of the
  height option, so the cap stays 16-41 cm under the eye (`EmberdeepBoardLayout.PumpHeightFor`). Owner's playtest round 2
  (2026-12-05): its cap stays 25 cm ahead of the eye (was 27.5) whatever the distance option (`PumpForwardFor`; it used to
  follow the board 1:1, which would have put it 37.5 cm out at the new default), beside the player's knee. Only a board
  pulled closer than its old corner spot takes it along, so it never stands in the plinth's side.
- **Fist hammer.**
  - A closed fist moving down onto the top of the handle, above a speed threshold, counts as one strike.
  - Lift above a rearm height before the next strike.
  - No grabbing, no snapping, no attaching. Either hand can hammer.
  - Threshold and rearm height are *tune*.
- Each strike throws a visible splash from the spout into the gem: an arc, a gulp sound, and the level rising.
- **Rhythm bonus.**
  - While you pump, ONE cue: a ring shrinks onto a fixed target ring around the cap and meets it on the beat. Nothing
    else changes in the window (headset test 2026-11-22: three "hit now" signals confused).
  - A strike inside the window gives bonus water and a clean "good pump" sound; an off-beat strike creaks. After any
    strike the target ring flashes briefly as feedback only: gold on the beat, rust off it.
  - Sits behind a toggle so feel tests can compare with and without.
- Starting numbers (*tune*): gem 40, strike 4, on-beat strike 7, beat ~0.55 s, passive 2.5/s.

### 3.5 Before a level

- The gem fills automatically when the level loads. No pumping before the level.

### 3.6 Hand swap

- Option "Water hand: Left / Right", default Right (owner's playtest 2026-12-05; was Left). A saved choice stays; an
  unknown stored value reads as Right (`EmberdeepWaterHand`). Settings > WATER HAND, or clearing saved data, changes it.
- It mirrors the aim hand, the gem, the pump side, the rim strip and the hints. The tray stays on the right (2026-11-22).

### 3.7 Aim indicator

- `EmberdeepPalmAimVfx.ShowAim`, one small mesh:
  - an arc from the palm to where the water lands (hidden while it flows: the stream is the curve);
  - a marker at the landing point;
  - a ground mark under each tree and burning sheep the shot will water (owner 2026-12-05, round 2 item 18): a flat
    hexagon on the top of the tile it stands on, one per tile: a blue rim just inside the tile's edge (`MarkTileShare` .96)
    over a faint fill. A crown hides the middle of its tile from the seat; the tile's front edge shows under it. The
    list is the spray's own (`SolvePalmShot`: what the stream flies through + the splash), so calm trees it soaks are
    marked too. The camp marks its fires and burning sheep the same way (`EmberdeepCampPlay.CampAimMarks`, a 3.5 cm
    hexagon on the ground).
- The splash circle is gone (2026-12-05): it drew `MagicRadius` round the landing point while the rule counts trunk
  centres (and sheep a bit further), and crowns overlapped it, so it misled. Pars untouched (visual only).
- No aim rings round crowns or burning sheep (owner 2026-12-03, item 5). The stream flies through trees, so a ring
  could not say which trees get water. The ground marks lie on the ground, never round a crown. The flame pins (§4.6) mark
  what burns. The dashed ember ring over the next tree to catch is the forecast (§4.4), not an aim cue.
- The preview is exactly what the spray does: `FireRescueGame.SolvePalmShot` flies the same packet through the same
  bodies (`WaterJet.Predict` = the jet's flight) and lists the trees and sheep crossed plus the splash.
  `EmberdeepPalmAimPlayTests` flies every sweep shot as a real packet and asserts the two match.
- History: 2026-11-22 crown rings + snap assist; 2026-11-28 first-hit stop with rings.

### 3.8 Rain Fan (back, owner 2026-12-03)

- **What it is for.** The wide, soft tool: it sprays a very wide area at less strength, so it shines on a big meadow or a
  flock of sheep. Bolt and Orb stay cut (§11).
- **Move.** Both open palms pushed toward the forest, side by side, held for 1 s (the footprint grows while it arms);
  then it sprays until a hand closes or turns away (`EmberdeepFanGesture`).
  - "Open" is palm water's gate (§3.2: openness .70 to start, held to .62, so a closing hand stops before a grab).
    The old start gate wanted every finger under 40 deg, which a relaxed hand misses.
  - A pinching hand is never a fan hand. The palms must stand >= 12 cm apart ACROSS the push: palm water brings the
    other hand in behind the water hand, so one open palm and a pressing fingertip never arm the fan.
  - From the moment it arms (both palms posed) it owns both hands: palm aiming, the pump hammer, piece grabs and the
    UI ray stand down. It never arms with a piece in hand, a hand on the UI, or the pause / level select open.
- **Water.** From the gem (one pool) at 21/s = 1.5x palm water's 14/s, so a full 60 gem fans ~2.9 s. It stops the
  passive-refill clock like palm water. No tank, no crystal, no shop.
- **Strength** (`FireRun.ApplyFanWater`, called for Fan packets from `FireRescueGame.OnWaterImpact`):
  - five lanes across +-20 deg, each splash 1.0 forest units round its landing point;
  - every tree and grass patch reached is soaked to FullSoak (blocks catching for the usual 8 s);
  - burning grass goes out at the first touch; a burning sheep goes out (palm water's sheep rule);
  - a burning tree cools at a third of palm water's rate (`MagicPower / FanTreeSlowdown`), so it takes ~3x the palm's
    spray time (2.25 s palm vs 6.7 s fan for a 100-heat tree at gem level 0). The cooling is per second of contact, not
    per packet, so overlapping lanes and pass-through packets don't stack.
- **Unlock.** `EmberdeepLevel.Fan`, set on the fan lesson (level 7 of 10, GREAT PASTURE, §8) and every level after
  it. Dev: F7 (editor and development builds) or `FireRun.FanDevOverride`.
- **Look and sound.** The aim shows the footprint: the outline round the five lanes' landing points, growing from a dot
  while it arms, bright green while it sprays (`EmberdeepSpellVfx.ShowStrip`). Sound: a PLACEHOLDER synthesized rain
  patter (`EmberdeepFanAudio`) over the flow hiss; the owner brings the real one.
- **First time.** A ghost two-palm push (`EmberdeepFirstHints.Move.Fan`) in front of the chest on a level that unlocks
  it, while the gem is at least half full and palm water's hint is done; retires after 2 real sprays. The spoken lesson:
  the spirit's three lines at GREAT PASTURE's Plan, as subtitles until the owner records them (§9 Levels).
- Desktop: hold 3 to fan where the mouse points.

## 4. The board

### 4.0 Hexagon tiles (2026-12-02; whole board 2026-12-03; solid columns 2026-12-04)

- The field is hexagon tiles instead of a square grid (owner's call). The owner's picks:
  - **straight columns** (flat-top hexes): every odd column sits half a row farther back, so rows zigzag and the sheep
    lanes between columns stay straight;
  - **pieces on tile corners**, where three tiles meet (since 2026-12-05 towers stand in the middle of a tile with no
    fuel, §5);
  - **visible hex plates**.
- Layout (`EmberdeepBoardLayout`):
  - Neighbouring tiles are 1.15 apart. Columns are 0.996 apart, and a lane is 0.5 from the trunks either side.
  - At most 8 columns and 7 half-rows: even columns 4 tiles deep, odd columns 3. The back row stays where the 4-row
    square field had it, so reach, the rim UI and the seated numbers don't change.
- Each tile holds one thing. Burns: a tree, grass. Never burns (no fuel): a cabin, bare soil (a clearing), rock, river,
  lawn. Map glyphs `T F g G . H ^ ~ ,` (key in the `EmberdeepLevels.cs` header).
- A cabin is the art kit's cabin at .7 of its modelled size (owner 2026-12-06: at full size, 1.6 x 1.4, it spilled over
  its hex), the safety bar and the label over the smaller roof (`FireDiorama.CabinScale`). Each cabin faces its own way,
  set per cabin in the level gym (Turn cabin, `LevelGym.md`; 0 = the door toward the player). Size and facing are looks
  only: the cabin's sim point, the water's target sphere and the tower keep-out are unchanged.
- Fire spreads only to the six neighbouring tiles. Reach stops short of the next ring (1.9 < 1.99), whatever the wind.
  So any tile without fuel is a firebreak, and a line of them (a river) splits the board.

**Whole board (owner 2026-12-03, item 4: "visible, like in Civilization").** Every tile of the board is a hex tile, out
to the plinth's edge, and each one reads from the seat.
- Border (`EmberdeepHexBoard`): every spot of the same lattice whose centre is on the plinth's top and isn't in the map.
  Border tiles never burn and carry no sim state.
  - Lawn by default. The front apron (the sheep's bank, the piece tray, the pause token) is always plain lawn.
  - Rock on about 30 % of the rim tiles and 8 % of the inner border tiles (a fixed hash per spot).
  - River: `EmberdeepLevel.RiverSide` runs one down that side from the back edge and out through the side edge level
    with the front row. A map's own `~` tile on the field's back line or outer column carries on through the border to
    the edge.
  - Rocks, rivers and decor keep .75 from sheep homes and 1.0 from the weathervane.
  - The edge is ragged on purpose, and river mouths stick out past it. Since 2026-12-04 the outline is jagged further
    along the sides and the back (`JagDrops` / `JagAdds`, a fixed hash per spot): rim spots near the plinth's edge drop
    out (notches), spots just past it get a tile (juts). Never notched: the field and its ring of neighbours, rivers,
    anything in a sheep home's or the vane's keep-out. The front (apron, front corners by the pump, tray, pause token,
    sheep pasture) keeps the plinth's outline exactly.
- River: lanes that cross a river tile get stepping stones (a ford), so sheep still run their lanes. No tower stands on a
  river tile (§5).
- Look (`EmberdeepHexTileView`, shader `Emberdeep/Hex Tiles`): the whole board is one mesh in one draw, no shadow
  casting. Solid hex columns since 2026-12-04 (owner's refs: chunky low-poly strategy tiles, a cosy tile cluster):
  - The tile cluster is the island. Every tile is a column: a flat top, a small bevel (~2 mm in, ~1.5 mm down) and earth
    side walls. Neighbouring bevels meet in a shallow light-brown V, the seam between tiles.
  - Heights by kind, over the tile's own ground: the field top 1.2 mm over it, rocks 4 mm higher, river water 2.8 mm
    lower, border lawn 1.4 mm lower (the play area stands a hair proud).
  - Tile heights (owner 2026-12-05: "some tiles a bit higher, some a bit lower"; medium picked; round 2 the same day:
    "tile height difference should be 2 or 3x more, right now it's barely noticeable"). Every tile has a lift
    (`EmberdeepHexBoard.Tile.Lift`), in steps of 12 mm, seeded by the level's map so each board is fixed:
    - `HeightScale` (default `DefaultHeightScale` 2.5, picked with 2x / 3x seat captures beside it) multiplies the first
      round's `BaseStep` .06 arena units (4.8 mm); every step count and rule below is unchanged. The board's rise and the
      `Quantum` (2.4 mm) stay as picked in round 1: a 2.5x rise lifted every level's back canopies .5-1.4 deg toward the
      panels over the board (the level select sank .12 deg under WINDY RIDGE's skyline, `EmberdeepSeatedViewPlayTests`),
      and the ask was the difference between tiles. Lifts per level at 2.5x: -1.2 .. +3.8 cm (were -.5 .. +1.9 cm).
      Another pick is that constant plus a par re-measure (§8: 2x gives today's ten pars, 3x the same as 2.5x). Captures:
      `EMBERDEEP_HEIGHT_SCALES=2,2.5,3` (`EmberdeepLevelCapturePlayTests`, one folder per scale).
    - The board rises ~1 cm (`BackRise`) from the front row to the back row, so the back rows show better from the seat.
    - A field tile is at most one step up or down (smooth noise plus a per-tile nudge, centred on the level's mean), and
      no tile next to a field tile is more than one step from it (a tile corner never spans more than a step and the rise).
    - Border tiles go one step down to three up, higher the farther from the field (a shallow bowl round the play area,
      up to ~3.8 cm with the rise at the far rim). The apron (sheep bank, tray, pump) stays flat at 0.
    - A river is one flat water level, the lowest land along it; its banks are taller where the land rises.
    - Heights are real in play: trees, grass, cabins, sheep and towers stand on their tile (`FireRun.BuildTiles`,
      `SheepGround`, `Spots`); water lands on the tile top under it (`WaterJet.GroundCrossing`, the level bot too); the
      palm ray, desktop mouse, orb drop and piece placement aim at the tile tops (`EmberdeepHexBoard.RayToGround`). A
      sheep climbs a step on its low side, all the way up at the edge, over its own radius (`SmoothLiftAt`, `EaseBand` =
      `AnimalRadius` .24; 2.5x: the 12-05 ease, halfway up at the edge, left a resting sheep's front half in the step). A tower stands on its tile's top (tile centres, 2026-12-05;
      before, on the highest tile at its corner with a stone footing down to the lowest). The
      pars re-measured unchanged at 1x; at 2.5x WELL HOLLOW 50 -> 25 (§8). A ray that meets a raised tile's side bites
      `WallBite` (.002) into it, so the point reads as that tile (`EmberdeepHexBoard.Raycast`).
    - Dev: `EmberdeepHexBoard.Flat` builds every board flat (before/after captures:
      `EMBERDEEP_HEIGHTS_BEFORE_AFTER=1`).
  - Walls only where a side shows: down to a lower neighbour, and on the island's edge (and into notches) down to the
    column's bottom, 4-8 cm deep by a hash per tile; a deeper column also shows its side under a shallower neighbour.
    Walls read a light warm soil band under the bevel (a whole step is soil), lighter rock lower down, dark only toward
    the bottom; rock tiles have stone sides. A wall's light is flattened a little toward the top's, so a step facing away
    from the sun stays a mid brown (owner 2026-12-05: the dark step walls read hard, as the seams had; `_SoilColor`,
    `_RockColor`, `_SoilDepth`, `_DeepFrom`, `_WallSoft`). So from the seat the near edge reads as hex columns.
  - Edges (owner 2026-12-05: the cream line and dark seam read "too hard and black"; ref: soft light-brown boundaries
    that still show the hexagons): each top turns softly toward a light warm brown over its outer fifth, the bevel
    carries that brown down to a slightly darker warm seam, and the bevel is lit nearly as flat as the top, so the V
    reads as relief, not a black groove. The edge chars and soaks with its tile. Tunable on the shader (`_EdgeColor`,
    `_EdgeTint`, `_EdgeFrom`, `_SeamDark`, `_BevelSoft`). River tiles have no bevel or edge band, so a river reads as
    one surface. (Lost when the workspace switched to cs:445 and restored from its automatic shelve sh:37 the same
    evening.) A grass tile's edge is dark green instead (owner, the same evening: "the edge dark green, not the
    ground"): its bevel carries the turf seed, and on its top the band starts where the turf thins into straw and goes
    further toward the green, so no pale ring is left outside it (`_GrassEdgeColor`, `_GrassEdgeFrom`,
    `_GrassEdgeTint`). Previewed live with MetaHackathon > Emberdeep Tile Edges.
  - Colours: deep moss under trees, straw under grass, soil, packed earth under cabins, gravel, water, lawn. A grass
    tile's straw carries a bed of short green strands the blades grow out of, a shade lighter than the blades so they
    still read as 3D, thinning out toward the rim (owner 2026-12-05; `_TurfColor`, `_TurfReach`). Along every
    bank the water turns a soft white (owner 2026-12-05: "white, like a fresnel; more real", replacing the sand bank):
    brightest at the waterline, falling off fast, its reach breathing with the ripples, patchy froth, and a fresnel sheen
    that brightens toward grazing views (`_ShoreColor`, `_ShoreWidth`, `_ShoreGlow`). Each tile is shaded a little
    differently from its neighbours, and green tiles drift a little warmer or cooler.
    Rock tiles carry three faceted stones.
  - Tile variety (owner 2026-12-05: flowers of different colours, pebbles, "rather than just one plain tile";
    `EmberdeepTileDecor.cs`, in the same mesh): a seeded handful of small props on every tile by kind. Lawn: flower
    clumps (white, yellow, pink, blue, violet; never red or orange, which read as fire or the forecast ember), clover,
    tufts, pebbles. Forest floor: mushrooms (cream, brown), fallen leaves, moss, twigs. Straw: seed heads, a few flowers.
    Soil: pebbles and sticks. Rock: gravel, moss. River: reeds along a land bank, the odd lily pad on a border river.
    Props keep clear of the tile corners, trunks, sheep homes and refuges, the vane, the rim decor and fords (a tower
    stands over a lawn's or clearing's props, astride a rock's boulder). A field
    tile's props take its state: they char with it and wilt (the shader lowers them by height x scorch). Dev:
    `EmberdeepHexTileView.DecorOff`.
  - Border tiles are a little duller and darker (90 % saturation, 90 % brightness; never washed paler), with fainter
    lines, so the playable field reads first. Water keeps its colour.
  - Lit like the V2 surface: the main directional light (colour, direction, shadow) over the same sky/ground
    hemisphere, then the time-of-day grade (`_EmberdeepDayGrade`, §8.1) on the lit colour; the line glow, firelight and
    ember stay ungraded. The Plan look's chalk takes the same tint. The water's sun glint follows the sun's colour and fades near the horizon.
  - Budget: 16.5-26.7k vertices per level with the steps and props, still one draw (12-04: 3.9-6.2k; 12-03: ~9k); the
    2.5x heights add none (the same walls, taller). Test budget 30k vertices, 20k prop triangles.
- Terrain (`EmberdeepBoardFit`): the authored terrain is hidden entirely (plinth, path, creek, loose rocks). Its meshes
  are still squeezed and keep their bounds, so it stays the measuring reference: the rim UI, the token, the tray, the
  results anchors and the sky window measured from it don't move. No free decor: every level, each rim plant cluster,
  lantern and rim-grove tree stands on a border lawn tile's centre, on its top, or is hidden.
- Each field tile still shows what stands on it, as the grass does: soaked = darker, burning = browning, charred =
  black, next to catch = ember. Grass tufts fill their tile.
- The front creek became the side river (default picked 2026-12-03, for the owner's review): the apron in front of the
  field is one tile row deep, and a river row there would leave no near bank for the sheep's pasture, the piece tray
  and the pause token. The sheep's refuge and pasture didn't move; they now gather on the front lawn without wading.

### 4.1 Fuels: tree and grass

- **Tree:** as today.
  - **Looks and heights** (owner 2026-12-06, item 4; visual and reach only: catch, burn and spread unchanged).
    `EmberdeepTreeLook` gives every field tree one of 7 looks made from the kit's Cedar and Broadleaf (proportions, crown
    tint, scale; no new meshes or materials, still 3 draws a tree): tall pine, cedar, young fir, bushy fir, round
    broadleaf, old oak, poplar. Its crown top is .75-1.35x the 2026-12-05 average tree (2.35 units).
    - The look comes from the level's Id and the tree's tile. The same level always grows the same trees, in the
      fireground, the level gym and the level bot (`FireRun.TreeLooks`, laid out after the tiles' lifts).
    - Hex neighbours never share a look. Where a look allows, their crown tops differ by .15 or more.
    - No crown (on its tile's lift) rises over the sight line from the default seat across `EmberdeepRimHud.CanopyTop`
      at the deepest row, where the readout strip, level select and shop stand. Tall trees can stand in front and in the
      middle, but get cut down toward the back.
    - Cabins stay in view. A tree between the seat and a cabin takes a look that stays under the line to the cabin's
      health bar. If none fits, it's cut down to that line, but never under .75x.
    - The pause token on the plinth's front corner keeps clear of every tree's box, flat and on the 30-degree board.
      A tree that would meet it is scaled down.
    - The strip sight line uses each tree's own distance from the eye (side trees sit nearer the horizon), from the
      flat and the tilted seat.
    - Picking order: the token clear, then a look no neighbour has, then a cabin left in view, then a height apart.
    - `Tree.Height` = crown top / 2.35. These follow it: the splash column (§3.2: ground to 1.9 x Height), the
      flames' foot and bough tongues, the burning updrafts and the celebration sparks.
    - These take the built tree's exact crown: the readout pins, forecast rings and see-through fade
      (`EmberdeepTreeReadout.SetShape`; its world-box measure skewed on the 30-degree default board), and goddess
      water's bodies.
    - The level bot uses the same crown (`EmberdeepTreeLook.Volume`). `EmberdeepPalmAim.BotTypicalCrowns` puts it back
      on the old single Typical crown x Height.
    - Tower pins stand .5 over the tallest crown within 1.3, and the grass halo .2 over it.
    - `EmberdeepTreeLook.Off` (env `EMBERDEEP_TREES_OFF=1`) brings back the 2026-12-05 trees and the bot's Typical crowns
      exactly, for A/B captures and bot comparisons.
    - Bot pars move (2026-12-06; not retuned, the levels' call). Looks on vs the table: WELL HOLLOW 25 -> 50,
      WINDY RIDGE 50 -> 45, HAYFIELD 50 -> 60, STONE FORD 50 -> 45, GREAT PASTURE 50 -> 55, FERN SLOPE 45 -> 75,
      EMBERDEEP 50 -> 55.
      - Most of that comes from the bot now flying through the real crowns. With the 12-05 trees and real crowns: WELL
        HOLLOW +25, HAYFIELD +10, STONE FORD -5, GREAT PASTURE +5, EMBERDEEP +5.
      - The new looks on top of that add FERN SLOPE +30 (one poplar beside the bot's arc) and WINDY RIDGE -5.
      - Numbers: `.agents/local/notes/emberdeep-handoffs/TREES-variety-heights.md`.
- **Grass** (*tune*):
  - short, so it never hides anything;
  - catches faster;
  - burns briefly at low heat;
  - quick to put out.
- Placing grass in the back rows also helps back-row visibility.

### 4.2 Wind

- Each level has a direction and strength. Wind can shift mid-level, with about 3 s of warning: the weathervane
  swings and gust VFX play.
- Fire spreads faster downwind.
  - Downwind neighbours catch first.
  - Reach is longer downwind (for example 2.2 downwind and 1.2 upwind; today it's 1.7 in every direction) (*tune*).
  - Hex tiles: every neighbour is 1.15 away, so wind only orders the six neighbours (the most downwind first, ties to the
    front). It never jumps a tile, and even straight upwind a neighbour still catches.
- It must read at a glance:
  - a rooster weathervane piece on the board;
  - wind streak VFX;
  - smoke leaning with the wind.
- Wind you can see (owner 2026-12-05, round 2 items 20-21; visual only: sim, forecast, bot and pars unchanged):
  - `EmberdeepWind` (on the environment VFX object) eases the run's wind and sets one global `_EmberdeepWind` (xyz =
    world downwind x strength, w = gust swell). Through a shift the direction turns at 110 deg/s and the strength moves
    .8/s; outside the fight it snaps to the run's wind, so Plan shows the level's lean (frozen). Zero on calm levels, in
    the camp, the main menu, under the level select and the shop, and in the legacy flow; reset on disable and at
    subsystem registration.
  - Trees and grass lean downwind (`EmberdeepV2Surface`, vertex stage, both passes so shadows follow): 3.5 mm x strength
    at a crown top / grass tip, plus ~2.2 mm x strength x (1 + swell) gusts rolling downwind across the board (~.35 m
    apart, ~.3 m/s, each tree its own phase). Weight = the vertex-alpha sway weight squared (a bend): trunks, stone and
    ground stay; a crown's base moves a tenth of its top. The old 1.6 mm idle wobble stays.
  - Streaks only while it blows: 3-12 high ones (length 1.2-2.6, three in front of the seat at strong wind), 1-8 low
    ones skimming .32-.54 over the tiles, under the crowns, and up to 10 tumbling leaves, all by strength; brighter and
    faster through a shift warning. Environment mesh cap 576 triangles (was 384). The legacy flow keeps the old drift.
  - Fire leans 2.5x more: flames .055, smoke .17 (m/s per unit strength); embers .2 and live up to 1.8x longer, so a few
    ride well downwind. They follow the eased wind (so they turn with the trees).
  - A steady wind bed (synth loop, 2D) at .17 x strength^1.2 in the fight (.45 of that in Plan and results), swelling
    up to 1.8x through a shift's warning; the vane's one-shot gust still marks the warning.

### 4.3 Wetness lasts

- Today a soaked tree resists spread for only about 1.1 s. Wetness decays at .7/s and `Spread()` skips a tree only
  while its wetness is ≥ .2.
- New: about 8 s for a full soak (*tune*), and wet trees look wet (darker, glossy). Soaking trees ahead of the fire
  becomes a plan.

### 4.4 Forecast

- Fire spread is deterministic, so the forecast can be honest: the next 1-2 trees to catch get an ember glow, in
  both Plan and Fight.

### 4.5 Fail rule

- Unchanged: Lost when charred trees ≥ the limit. It shows in-world as a meter next to the board.

### 4.6 Readability

- The heat bar sits clear of the canopy.
- A burning tree keeps a readable minimum flame until its heat reaches 0, then gives a clear "out" puff.
- Burning trees show a marker above the canopy that can be seen past the front rows.
  - Trees differ in height since 2026-12-06 (§4.1). Each pin stands on its own tree's measured crown. A tower's pin
    stands over the tallest crown near it, and so does a burning grass patch's halo.
- Front trees between the eye and the aim point fade out. Use a dither fade, not a transparency pass.
  - Since 2026-12-03 the aim point is on the board (§3.2). Front trees on the line from the eye to the landing point
    fade. A tree whose trunk stands within its crown's reach of the landing point stays solid (it is the one aimed at).
- Burning sheep (owner 2026-12-03, item 3) carry the same flame pin and bar as trees, in the same mesh and draw
  (`EmberdeepTreeReadout`). The bar is `Animal.Health`: it drains `FireRun.SheepBurnPerSecond` .024/s while the sheep
  burns, and the sheep is lost at 0 (~42 s from full). The pin stands over its flames and follows it as it runs. It goes
  away when the fire is out or the sheep is lost.
  - Camp How to play shows it too. The camp sheep never dies, so its bar drains only to .35 and refills when it is put out.

### 4.7 The animals (owner 2026-12-05)
The rescued flock is six Quirky Series animals (v1.4, Omabuarts): Sheep, Hog, Jackrabbit, Bear, Deer, Raccoon
(`EmberdeepAnimal`; assets in `Assets/FireRescue/Art/Animals/<Kind>/`, kit `Resources/EmberdeepAnimals`). The game's
words still say "sheep" for the flock, and the rules, radii and pars do not change with the animal.
- **Who stands where.** HOW TO PLAY and the camp's two grazers stay sheep. Every level deals all six in its own order (a
  stable shuffle of the level's name, `EmberdeepAnimalMix`): a flock of up to six never repeats an animal, past six it
  deals again, never the same animal twice in a row, and a level always shows the same animals. The night finale's
  saved flock is dealt the same way (seed "finale"). The credits give each name its animal: Yiyang = hog, Dan Qiao =
  jackrabbit, Anran = bear, Lei Qian = sheep, Chenghao = deer, Ruizhe = raccoon (`EmberdeepCamp.CastAnimals`).
- **Size and look.** Each model (LOD1, ~1.6-2.3k triangles, 9-10 bones) is brought to the old sheep's size (geometric
  mean of height and length) times its kit `Size` (bear 1.1, jackrabbit .95), facing the player as the sheep did. Lit
  by `Emberdeep/V2 Critter`: its 16x4 palette, point sampled, under the V2 surface's light, time of day, Plan chalk and
  camp night.
- **Motion.** The 18 clips (10 frames at 24 fps each) play through a manual PlayableGraph on the domain clock, slowed per
  clip (`EmberdeepAnimalMotion.Speed`). Lost: Death (belly up) and the old shrink. Held: Swim. Burning: Run, or Fear
  standing. Walking: Walk, Run past 1 board unit/s, paced by speed. River dance: Bounce on the hop. Grazing on the
  bank: Eat. Frightened: Fear. Otherwise Idle_A, with Idle_B or Idle_C now and then. Cross-fades .15 s. The finale and
  credits dances blend Bounce .6 with Idle_A.
- **Petting.** Unchanged rules (§9, `EmberdeepSheepInteraction`). A pet plays one of Jump, Spin, Bounce, Roll, Clicked
  over whatever plays, never the same one twice running on an animal, with the pet sound and the heart. Eyes are blend
  shapes: a blink every ~3.4 s, happy while petted or celebrating, shrunk with fear, sweat while burning, dead when lost.
- **Sound slots.** Each animal has Voice / Alarm / Pet slots on the kit asset. Voice is the animal's own call: its calm
  calls, burning reminders, river cheer and pet sound are baked from it, as the sheep's from its CC0 bleat. Alarm and
  Pet, when filled, play as is. Every Voice holds a recorded call (2026-12-05, sources and licences in
  `AnimalSounds.md`; the raccoon's is CC BY 3.0, credited on the credits page). An emptied Voice falls back to a
  synthesized placeholder call (`EmberdeepAnimalVoices`). Sound files go under `Art/Animals` so they import mono and
  decompressed on load (`EmberdeepAnimalImport`), which baking needs.

## 5. Pieces

- **Placing.**
  - Take a piece by hand from a tray beside the board.
    - Headset test 3 (2026-11-22): pinch it (thumb and index meeting within ~3 cm of the piece) or grab it (a hand that
      opened near it closes with the palm or a fingertip within ~5 cm). Distances are to the piece's visible box. The
      piece a hand would take glows first. Opening the pinch or the hand lets it go. Placed pieces in Plan follow the same
      rules. Details: `EmberdeepPieceGrasp`.
    - Letting go (owner playtest 2026-12-05, item 10; it felt sticky): a pinch lets go at 2.5 cm (`PieceRelease`; 3 cm
      before) even with the other fingers curled (only a real fist, closure over .7, keeps it; the grab's .42 did
      before), a grab at closure .28 (was .20, a flat hand). The tower goes down where the ghost was 100 ms before the
      hand opened (`FireRescueGame.DropLookBack`: opening moves the fingers). The hand that let a piece go can't take that
      piece again until it has moved 6 cm or .4 s have passed (`RetakeMove` / `RetakeSeconds`): it re-armed at once and
      picked the tower straight back up.
    - The first time towers appear, a short tip over the tray's tower says what it does (until a tower is set down; SHOW
      HINTS brings it back).
  - Set it down in the MIDDLE of a tile (owner playtest 2026-12-05, items 13 + 14; tile corners, between three trees,
    before). Any tile with no tree, cabin or water takes one (round 3, 2026-12-05: "a perfectly fine empty tile is red";
    a fuel-free rule left one field tile on TOWER HILL): a field clearing, grass, lawn or rock tile, or a border lawn or
    rock tile whose rain would reach the field (within the 2.1 radius of a field tile, so two rings out), never the
    front apron (tray, sheep bank, pump), nor by the weathervane, nor on a border tile holding rim decor (a lantern, a
    rim bush or a grove tree: `FireRun.BlockTiles`, from `FireRescueGame.DressBoard`, which keeps decor off the tiles
    touching the field) (`FireRun.Spots`, `SpotKind`). A grass tile keeps its grass: fire on the tower's own tile burns
    it down like fire next to it. One tile, one height: the tower stands on its tile's top (the stone footings went; a
    rock tile's tower straddles its boulder). Levels paint a clearing where a tower should stand in a field (§8).
  - The ghost stands in the middle of the tile under the carried tower, the tile outlined, with the rain ring, in one of
    three colours (round 3): **red**, it can't go here (no ring; let go and the tower goes back to the tray); **yellow**,
    it goes here but fire is near (tower v2's red and amber, below, with the warning tower pin over it); **green**, it
    goes here and no fire is near.
  - Not on a spot a burning sheep (or burning grass) is on, nor where a waiting sheep or an off-grid cabin is, and never
    with the ray.
  - Nothing of the pieces shows outside Plan and Fight, nor while the level select or the shop is open (item 17: the
    tray's towers stood under the board behind the level select; item 15: the footing stayed after the win).
- **Supply.** Each level hands out a fixed number of water towers (1-3). Upgrades add slots.

| Piece | When you place it | What it does | Notes |
|---|---|---|---|
| Water tower | Plan or Fight | Arrives full. Goes off once, on its own, when fire comes within its radius: a .75 s wind-up, then 4 s of rain over 2.1 (its own tile and the 12 nearest: the 6 neighbours at 1.15 and the next 6 at 1.99; the ring after is 2.30 out), measured flat (a column of rain, `FireRun.InRain`), so a raised or sunken tile is in or out by where it stands. Burns down when fire reaches the tiles next to it (tower v2, below). | Replaces "spray the tower to fill it". A defensive placement since 2026-12-04. |

  The excavator (a firebreak drawn along tile edges) and the plane drop (earned in the fight) were cut for the store build
  (owner 2026-11-22); their code, tests, level fields (`Excavators`, `Plane`, `DigHint`) and gym tool went with tile-centre
  towers (2026-12-05), so there is one placement system.

- **Water tower v2** (owner 2026-12-04, D3: a defensive placement, not place-and-win). Before it, a tower set among
  burning trees rained at once and won the area. Numbers: `EmberdeepPieceTuning`; rules: `FireRun.Pieces.cs`.
  - **Health 0-1.** Burning tiles among its (up to six) neighbouring tiles drain it: from full to destroyed in 1.5 s with
    one burning, 1.2 s with two, 1 s with three, .9 / .8 / .7 s with four to six (`TowerBurnSeconds`; the last three were
    added with tile centres and all fall inside the wind-up). Fire on its own tile (its grass, a burning sheep) counts as
    one. Nothing heals it.
    Palm or fan water on those tiles stops the damage because they stop burning.
    - Tuning note: the owner's first numbers were ~3 s with one and ~1 s with three. On the real levels nearly every corner
      next to fire has ONE burning tile (the starting fires stand alone), and 3 s let such a tower rain 56% of its shower
      before it fell. 1.5 s keeps it to a sliver (19%).
    - Tile centres: a tile has six neighbours, so two neighbouring fires can never both be in a tower's rain without one
      of them being next to it (red). A tower that rains on a fire at the bell stands one tile clear of it (amber).
  - **Wind-up.** Fire entering its radius sets it off: it creaks and shakes for .75 s (`TowerWindUpSeconds`), then rains
    the full 4 s. Dropped in next to burning tiles it falls during the wind-up or after a sliver of rain (at most .75 s of
    4 s). Placed ahead of the fire (fire in its radius, none next to it) it rains the full 4 s: the next catch is 6 s or
    more away on every level, and the rain soaks its neighbours. Both are checked on every spot of every real level
    (`EmberdeepPieceTests.OnTheRealLevelsATowerInTheFireFallsAndOneAheadOfItRainsInFull`).
  - **Destroyed.** It tips over and collapses (~.55 s, crash, dust) into a charred stump: a scorched disc, leg stubs, the
    blackened tank on its side, glowing embers. A shower stops mid-rain. The stump keeps its tile for the rest of the
    level and can't be lifted or reused.
  - **Pin and bar.** Once damaged it carries a pin like the trees' (same mesh and draw, `EmberdeepTreeReadout`): a small
    blue water-tower glyph instead of the flame (a water drop read as a flame), the bar its health (blue, flashing red
    under .35), a small flame at the glyph's feet while a tile next to it burns. It stands at 3.2 (above the neighbouring trees'
    pins) on a thin stalk down to the tower's top. When it falls, a grey cracked leaning tower shows for 2.5 s.
  - **Warning while held** (Plan tray drag or grasp, and placement in the Fight), `FireRun.TowerRiskAt`:
    - **Red** (`Doomed`): a neighbouring tile burns now. The ghost, its rain ring and the tile outline turn red, and a red
      cracked, leaning tower pin with a flame at its feet stands over it: it will be destroyed.
    - **Amber** (`AtRisk`): a neighbouring tile is unburnt fuel next to burning fuel (within a catch). Amber ghost and
      outline, amber tower pin.
    - Placement is still allowed on both. A spot it can't take at all (occupied, a burning sheep on it) and a tile that is
      no spot keep the old red without a pin.
  - **Level bot.** Reads the ghost: a red hint moves to the non-red spot within 2.1 (two rings of tiles) that keeps the
    most of the hint's fires in its rain and takes the fewest others, then non-amber, then nearest; an amber hint moves
    only to a safe spot within 1.4 (the next tiles) that rains on exactly the same fires. The authored hints are never red
    and never moved (`EmberdeepLevelTests`); re-authored for tile centres 2026-12-05 (§8).
  - TOWER (+.4 radius) and SLOT upgrades are unchanged. Sounds are placeholder synths (creak, collapse).
- **Art:** placeholder geometry first (water tower, weathervane, tray, grass), then an art pass. Who does the art
  is still open.
- **Reach: shrink the board** (owner's decision, 2026-11-21; turning or sliding the board was considered and dropped).
  - Today the trees sit 0.56-1.02 m in front of the eye and about 0.65 m below it, so seated hands can't reach the
    middle and back rows (`FireMiniature.Place`; `FireRun.cs` rows at `z = 3 + row*1.15`; scale .08).
  - New field: at most **4 rows deep** (about 28 cm) and wider instead (up to 8 columns, about 70 cm), keeping the .08
    scale so trees and sheep stay readable. Go to .07 only if device tests show reach is still short.
  - The island and plinth shrink to fit.
  - Default placement: front row about 30 cm from the eye, back row about 58 cm, board top about 45 cm below the eye
    (desk height). Everything is within seated reach.
    - Headset tests 2026-11-22: test 1 moved it to front row 40 cm / top 36 cm (`EmberdeepBoardLayout`, still the base
      of the options); test 2 settled on options -14 cm height / +6 cm distance as the default (front row 46 cm, back
      row ~74 cm, top 50 cm under the eye, ~40° down to the middle of a 4-row field); test 4 moved it to +12 and tilted.
    - Owner's playtest round 2 (2026-12-05): +10 on the DISTANCE readout, so the default is -14 / +22 (front row 62 cm,
      back row ~90 cm flat / ~86 cm tilted, ~33° down to the middle flat). The hands' own targets were brought nearer for
      it: the pump (§3.4) and the start bell (§11b). The level bot still measures pars from the +12 seat
      (`EmberdeepLevelBot.ParSeatDistance`); from +22 two pars would move, HAYFIELD 50 -> 60 and FERN SLOPE 45 -> 70
      (owner call).
  - Watch on device: the view is steeper than today (about 45° down to the middle of the board, against 39° today),
    and the rim sits low in your view. That's why the rim HUD tilts up toward the eye (§11b), and why §10 has height and
    distance sliders.

## 6. Plan phase look: time stopped

- **Entering Plan:**
  - The board desaturates to a whitish grade.
  - Fire and smoke freeze mid-motion.
  - The ambience drops to a low hum.
- **Pressing Start:** colour floods back from the centre and the fire resumes with a whoosh.
- **Implementation:** keep it on the board itself (a material keyword or global float, plus pausing the particles).
  No full-screen post pass, because of the Quest 2 cost.

## 7. Progression (slim)

- Coins come from saved sheep, saved cabins and stars.
- Upgrades: bigger gem, stronger pump, +1 piece slot, larger tower radius. About 4-6 items in total, with no
  tuning tree.
- 2026-12-03: a fifth, **REFILL** (the gem's passive refill, §3.3), the pump's rival path at the same prices
  (60 / 140 / 260). The upgrades page has five tiles, the water ones together: GEM PUMP REFILL SLOT TOWER
  (`FireRescueGame.Upgrades.cs`: board 2.2 wide, tiles .38 at a .405 pitch). REFILL shows the rate PER SECOND
  ("2.5", green "5" on hover), a picture of the gem with drops falling in, and counts for the upgrade star.
- A new expedition (`FireRun.Restart`) resets every upgrade, the pump and REFILL included (the pump used to survive it).
  A level replay keeps them.
- New piece types arrive with the levels, not from the shop.

## 8. Levels

- **10 levels** (owner item 8, 2026-12-03; was 6). The palm lesson, then nine incidents; EMBERDEEP stays the finale.
  Four new levels come before it. Each level introduces one thing and teaches it through the board, with no text.

  | # | Name (zh) | Chip | Teaches |
  |---|---|---|---|
  | 1 | CLOVER MEADOW 三叶草甸 | PALM | palm water, sheep |
  | 2 | WELL HOLLOW 老井坳 | PUMP | the pump |
  | 3 | TOWER HILL 水塔岗 | TOWER | towers, the Plan phase (spirit line) |
  | 4 | WINDY RIDGE 大风岭 | WIND | wind (spirit line) |
  | 5 | HAYFIELD 干草坡 | GRASS | grass |
  | 6 | STONE FORD 石滩渡 | RIVER | river and rock tiles are firebreaks: the board's shape |
  | 7 | GREAT PASTURE 大牧场 | FAN | the Rain Fan (§3.8; three spirit lines): a meadow and a flock behind a burning hedge |
  | 8 | FERN SLOPE 蕨坡 | FLOCK | the fan again: a flock against a hedge, wind blowing the meadow fire into it |
  | 9 | STORM VALE 风暴谷 | STORM | everything in a full-strength wind that turns: river, rock, meadow, cabin, towers, fan |
  | 10 | EMBERDEEP 余烬深林 | FINALE | everything; the hardest level; the camp finale follows |

  - Names without "sheep" (owner 2026-12-06; the levels mix six animals since 2026-12-05): CLOVER MEADOW 三叶草甸 was
    SHEEP MEADOW 牧羊草甸, FERN SLOPE 蕨坡 was SHEEPFOLD 羊圈坡. Their ids stay `sheep-meadow` and `sheepfold` (the save
    keys on the id, and so does a level's animal mix, `FireRun.AnimalSeed`). Older notes and logs use the old names.
  - `Fan` is on from GREAT PASTURE (the level whose `Lesson` is Fan) to the end.
  - The excavator and the plane stay cut (owner 2026-11-22); their code went with tile-centre towers (2026-12-05).
  - The fan levels have no pieces, so a SLOT upgrade adds no tower there (it adds towers only where a level has pieces).
  - A flock is at most 9 sheep: the bank holds one row of 9 (`FireRun.PastureRowSlots`); a second row would stand on
    the first.
- **Level assets** (LEVELDATA 2026-12-05, `Docs/Emberdeep/LevelData.md`). Each level is an `EmberdeepLevelAsset` in
  `Assets/FireRescue/Levels/`, played in the order of `Resources/EmberdeepLevelOrder`.
  - **Board:** the whole board explicitly, field and border tile by tile, with kinds, starting fires and height steps;
    sheep homes; cabin spots.
  - **Play:** the fire clock (seconds between tree catches, seconds to char), wind, piece set, the fan, burn limit and
    the Plan hints (one tile per tower, `EmberdeepSpot`: the tower stands in its middle).
  - **Level:** name and chip (en + zh), lesson, hour, stars (par, star 2's burnt limit, star 3's optional sheep count)
    and rewards.
  - **Position in the order is order only** (unlocks, next level, the finale after the last). Lessons (palm, the Plan
    spirit's tower / wind / fan), names, chips, hours, stars and rewards are the level's own.
  - **Map text:** the ASCII map (key in `Runtime/EmberdeepLevels.cs`) is the import/export format, and Auto border / Auto
    heights keep the generators the code levels used.
  - **Proof:** the 10 code levels were exported with their generated border and heights. `EmberdeepLevelDataTests`
    proves every board, fight start and bot time equal to the code table's, and the code table is gone.
  - **Gym** (2026-12-05): levels are made and tuned in the level gym (MetaHackathon > Emberdeep Level Gym; the designer's
    guide is `Docs/Emberdeep/LevelGym.md`): paint the real board, Validate, Measure par, the fire preview, Play this level.
  - **History:** first pass LV 2026-11-22; hex tiles 2026-12-02; whole-board hex tiles with ROCK `^`, RIVER `~`, LAWN `,`
    2026-12-03 (§4.0); jagged play areas 2026-12-04; assets 2026-12-05. The final layouts are the owner's call.
- **Jagged play areas** (owner 2026-12-04: "jagged edges, instead of just straight row/column"; reference: a cosy hex
  tile-placement game's organic fields). No field is a full block of its columns and half-rows: 1-4 tiles are cut from
  the back, the sides and the front (a space in the map: the spot becomes border lawn, 1.4 mm under the field, or a
  border rock), so bays of one or two tiles leave the tiles beside them standing out as bumps. Every level is cut
  differently (31 cuts over the ten maps; trees 152 -> 125, grass 44 -> 40). Rules:
  - cut only inside today's box (columns and field lines unchanged: the border's notches and juts hash on the column
    count; the sheep homes and the vane stand behind the back field line), never a starting fire, never so that a field
    tile is left without a field neighbour;
  - the lesson pieces stay whole: the flock levels' hedges, rivers and fords, rocks, cabins, the meadows' runs, the
    sheep lanes and homes, the tower hint tiles (none red, none moved by the bot);
  - re-bot every cut: a cut beside a starting fire can reorder the whole fire (STONE FORD's back-left corner tree:
    29 s -> 46 s and its river stopped mattering; WELL HOLLOW's second-column back tree: a player who never pumps
    38 s -> 52 s; EMBERDEEP's tree between the back fires: a cabin lost; GREAT PASTURE's right-side meadow: one of the
    nine players over par), and a cut can leave a tree whose only fuel
    neighbour chars on the same frame as a catch when TreeBurn is a whole number of catches (a forecast miss).
- **Balance after stream water** (LEVELS 2026-12-03). Water flying through trees (§3.2) made the old levels 2-3x easier
  (bot at 20-53 % of par). Fire load the hinted towers don't reach is the real difficulty dial: a tower set by a starting
  fire rains at the bell, and the catch clock alone barely moved the bot. So the trivial levels got more starting fires
  out of the towers' reach, and their clocks retuned:
  - TOWER HILL: 6 fires (+2 in the near grove), catch 12 s (was 10).
  - WINDY RIDGE: 6 fires (+2), catch 10 s (was 7), 66 s to char.
  - HAYFIELD: +1 fire by the sheep, catch 8 s (was 10), 74 s to char.
  - EMBERDEEP: +3 fires behind the front, both meadow patches alight, 94 s to char, the fan on.
- **Pars** = 1.5x the level bot's median over its nine players (the plain campaign bot, no upgrades), rounded up to
  5 s, and at least 1.15x each water path's median (§7); every one of the nine players clears within it. Level bot (s):
  plain single run / nine-player median (range). Re-set 2026-12-05 after the waiting flock (cs:416: on the compact board
  the flock waits behind the grove until every fire is out), on the jagged maps with tower v2 (§5), then again for the
  2.5x tile steps (HEIGHTS2, §4.0; the sheep's new step ease included), and for tile-centre towers (ember-towers3
  2026-12-05: the six tower levels' rows; the bot measured from the +12 seat, `ParSeatDistance`):

  | # | Level | Par | Idle loss | Bot | 9 players | Pump-only | Refill-only | Without |
  |---|---|---|---|---|---|---|---|---|
  | 1 | CLOVER MEADOW | 35 (35) | 58.0 | 18.5 | 20.1 (14-28) | 20.1 | (not gated) | |
  | 2 | WELL HOLLOW | 25 (50) | 60.0 | 14.9 | 14.9 (13-16) | 13.2 (L1) | 21.6 (L1) | no pump 32.4 (2 stars) |
  | 3 | TOWER HILL | 50 (50) | 62.0 | 29.8 | 31.8 (29-37) | 27.8 (L2) | 33.8 (L2) | no tower 55.7 |
  | 4 | WINDY RIDGE | 50 (50) | 66.0 | 30.0 | 32.8 (30-45) | 28.8 (L2) | 35.0 (L2) | no tower 42.0 |
  | 5 | HAYFIELD | 50 (50) | 74.0 | 32.3 | 32.2 (27-48) | 28.1 (L3) | 31.0 (L3) | no towers 93.8 |
  | 6 | STONE FORD | 50 (45) | 80.0 | 27.8 | 30.6 (28-35) | 27.2 (L3) | 27.8 (L3) | river/rocks as trees: 47.4 (9 players, 1.55x) |
  | 7 | GREAT PASTURE | 50 (50) | 84.0 | 35.5 | 32.8 (26-36) | 25.9 (L3) | 26.9 (L3) | no fan 67.6 |
  | 8 | FERN SLOPE | 45 (45) | 86.1 | 26.5 | 28.7 (23-45) | 23.2 (L3) | 26.3 (L3) | no fan 37.8 |
  | 9 | STORM VALE | 50 (70) | 89.1 | 30.5 | 30.5 (26-33) | 27.4 (L3) | 29.2 (L3) | no towers 95.1 |
  | 10 | EMBERDEEP | 50 (55) | 94.0 | 31.5 | 31.5 (27-34) | 26.7 (L3) | 29.7 (L3) | no towers: lost |

  Par in brackets: at 1x heights (cs:427, the rule's then; for the six tower levels: before tile centres). The 2.5x steps move one: WELL HOLLOW 50 -> 25 (one starting
  fire stands on a sunken tile; from 2.5x steps up the first volley's arcs to its neighbours cross it, so no tree catches:
  nine players 12.5-16.0 s, were 16-33 s; refill-only 21.6 s, was 42.0). 3x gives the same ten pars, 2x today's (WELL
  HOLLOW 50). Before cs:416 (JAGGED, tower v2) they were 35/45/50/50/50/45/60/55/70/60.
  Paths at the upgrade level a plain campaign's coins buy
  (L1-L3, both at the same spend). Both paths clear every gated level within par (median of nine); the coins buy level 3
  of either path by HAYFIELD. Full table: `Logs/EmberdeepUpgradePaths/paths.md` (the gate writes it).
  - The waiting flock made the two flock levels chaotic: sheep beside a burning hedge tree relight every few seconds, and
    a player who douses burning sheep first gets stuck there while the hedge burns (GREAT PASTURE's nine players 41-74 s,
    the fan worth nothing: the bot cleared faster without it; FERN SLOPE 28-71 s). Both got one hedge fire moved to the
    hedge's end corner and the hedge's front-left tree cut, same clocks: GREAT PASTURE 26-36 s, no fan 2.1x; FERN SLOPE
    23-45 s, no fan 1.4x. STONE FORD's cuts moved (one of nine was at 49 s against 45; catch 11 instead made its river worth
    only 1.15x). The rest kept their maps; WELL HOLLOW's par rose to 50 (the refill-only player 42 s), EMBERDEEP's fell to 55.
  - Tower v2 had moved the two ends: STORM VALE harder (its towers had sat on red corners beside their fires; par 70) and
    EMBERDEEP easier. The level bot does not use the fan on STORM VALE (no fan: the same 46.4 s); not gated there.
  - **Tile-centre towers** (ember-towers3, 2026-12-05; §5). A tile's six neighbours make every tile next to a starting
    fire red, so the old hints (corners aimed at the fires) could not carry over: every hint is now a tile one clear of
    fire (amber) or safe, never moved by the bot. Where the level's pocket had no such tile, a clearing was painted there
    and the fires next to it moved one tile out (the nearest tree outside the pocket's ring), keeping the fire count:
    TOWER HILL (5,2) by the river; WINDY RIDGE (2,0) (a front fire; (4,0), the old corner's tile, halved the downwind
    catches); STONE FORD (6,1) (its river still worth 1.55x); EMBERDEEP (1,1) and (6,3) plus the border rock (8,0)
    (fire everywhere left no other non-red tile; 14 fires, was 15). HAYFIELD: the field rock (5,0) and a painted clearing
    at (7,1), no fire moved. STORM VALE: border lawn (-1,1) and (3,3), no edit. STORM VALE drops 70 -> 50 (its towers no
    longer stand beside their fires; owner call), EMBERDEEP 55 -> 50, STONE FORD 45 -> 50; the rest keep theirs. Each
    asset's Notes say what changed.
- **Gate** (EditMode): `EmberdeepLevelTests` (fits the board; no-player loss in 25-100 s, growing level by level; the bot
  clears within par with no sheep lost; hint tiles are spots, legal, unmoved and in reach; the forecast honest; each level's new thing
  matters: no pump / no tower / calm / no towers / river and rocks as trees / no fan, worse each time) and
  `EmberdeepUpgradePathTests.BothWaterPathsClearEveryLevelWithinPar`.
  - The level bot (`Editor/LevelTools/EmberdeepLevelBot*.cs`, editor assembly `FireRescue.LevelTools` since LEVELDATA;
    `MeasurePar` applies the par rule for the gym) uses the Rain Fan on fan levels (`EmberdeepLevelBot.Fan.cs`):
    it fans when the footprint's worth (burning grass 1, burning sheep 2, burning tree .25) reaches 3, pays the hands'
    switch plus the gesture's arming second, sweeps the footprint to the best aim, and stops below worth 1 or when the
    gem is dry. Flight, lanes and water rule are the game's. Tuning helper: `EmberdeepLevelBot.Tune(stage, map)`.
- Seated Plan and fight captures: `EmberdeepLevelCapturePlayTests` (`Logs/EmberdeepLevels/`, or the folder in
  `EMBERDEEP_LEVEL_CAPTURES`).

### 8.1 Time of day (owner D4, 2026-12-04)

The day moves on through the levels toward the night finale.

- **Schedule.** 1-2 morning, 3-4 late morning, 5-6 afternoon, 7-8 golden hour, 9 sunset, 10 dusk (blue hour: darker
  and cooler, still fully readable, the fires the brightest thing on the board). Night is the finale's alone (§9), and
  it now falls from dusk.
  - Each level sits at an hour on one clock (7.5, 8.5, 10, 11.5, 13.5, 15, 17, 17.8, 18.7, 19.4): the level asset's
    `Hour` since LEVELDATA (2026-12-05); a level without one takes this schedule at its slot. Six keyframes on that
    clock make the looks (`Runtime/EmberdeepTimeOfDay.cs`), so the two levels of a period differ a little.
  - A replay uses the level's own time. The camp shows the time of the level just played, and the morning before the
    first (`EmberdeepTimeOfDay.LastPlayedStage`). After the last level that's dusk, and the finale's night falls from it.
  - A level opens at its time. The next level in the same scene eases to its time over 3 s.
- **What changes.** `EmberdeepDaylight` applies a look:
  - **Sun** (the scene's one directional light, under the board or camp set): colour, intensity, elevation and azimuth,
    shadow strength. The sun rises on the right, passes behind the seat (the board's front stays lit), and sets low on
    the left, so the shadows swing across the day. At dusk it's a weak, cool, high sky light with faint shadows.
  - **Ambient** (`RenderSettings.ambientLight`). Only Unity-lit materials read it. The Emberdeep shaders keep their own
    sky/ground hemisphere and take the time's tone from the board grade.
  - **Sky window** (`EmberdeepImmersiveSky.SetDay`): gradient, the sun's glow on the board's sun side (in the window's
    frame, so it follows the placement), a low sun disc at golden hour and sunset, tinted hills and clouds.
  - **Board grade**, global `_EmberdeepDayGrade` (rgb tint, a = strength; unset 0 = none).
    - `color.rgb=lerp(color.rgb,color.rgb*_EmberdeepDayGrade.rgb,_EmberdeepDayGrade.a)` runs on the lit colour of the
      V2 surface, hex tiles, creek and sheep. It runs before the firelight, the forecast ember and emission.
    - The Plan chalk (§6) takes the same tint.
    - Flames, embers, heat bars, pins, the rim HUD and the forest UI skin are not graded.
- **Finale.** At night n, the grade's strength scales by 1-n and the lamp eases back to the old fixed evening lamp, so
  full night is the approved night look.
- **Outcome moments** (§2.3) still flare and dim the lamp. The daylight leaves the lamp alone while a moment holds it.
- **Resets.** The grade goes back to 0 on disable/destroy and at subsystem registration, so menus and the other games
  never inherit it.
- **Budget:** no extra light, camera, pass or texture. Per frame: one global vector, the sky material's seven vectors
  and the lamp's colour and intensity. The sun disc sits behind a uniform branch.
- **Tests and captures.**
  - Tests: `EmberdeepTimeOfDayTests` (EditMode) and `EmberdeepDaylightPlayTests` (PlayMode).
  - The PlayMode run also writes captures to `Logs/EmberdeepDaylight/`, or to the folder in
    `EMBERDEEP_DAYLIGHT_CAPTURES`: per level, the seated Plan view, the sky, the fight and the view from above; the camp
    after levels 5 and 10; the finale's night fall.

## 9. Camp

- The camp tutorial never starts by itself (headset test 2026-11-22). The first NEW GAME / CONTINUE before it was
  ever done asks once: NEW HERE? HOW TO PLAY (runs it, then the game starts) or SKIP. The answer is remembered.
  "How to play" in the menu plays it any time.
- It teaches the hand actions at camp scale (.27, against the board's .08):
  - put out the campfire with palm water;
  - top the gem up at the pump: it glows for the whole step, and the step teaches on the water the campfire left (no
    emptying, no relight; owner 2026-11-22). A gem run dry while the campfire still burns goes to this step at once
    (its lines, ghost and pump), then back to the campfire; done there, it goes on to the sheep, so the pump is taught
    once (owner's playtest 2026-12-05: a dry gem before the pump step left the player stuck). The step chips read each
    step's own done fact (`EmberdeepCampTutorialFlow.Detour`, `ChipDone`);
  - watch a scripted sheep catch fire, run, and light a nearby tree; put both out;
  - pet the sheep.
- **Voice-over** (owner, 2026-11-22). A sarcastic, cynical forest spirit talks the player through it:
  - who: a small blue glowing orb with a bright core, a soft halo, circling fairy motes and falling dust. It comes out
    of the tent, hovers bobbing over the island's left half, and goes back in when it is done or on SKIP
    (`EmberdeepForestSpirit`);
  - voice: English only, voiced by the owner, script v2 (`.agents/local/vo/script-v2.md`). 15 lines, processed with
    +3 semitones, smaller-creature formants and an open-air tail, at -18 LUFS
    (`Resources/EmberdeepVoice`, `EmberdeepSpiritLines`);
  - subtitles: under the orb, en + zh-Hans (a Translations.tsv row per card).
    - Legibility: on a near-opaque dark band, with outlined, drop-shadowed letters.
    - Timing: each card shows as its first word starts. Card times were measured against the audio by word alignment,
      and the clock follows the playing clip's position.
  - pauses: about 1.1 s of silence between chained lines (PauseAfter .8 s), and about 1.4 s after a joke or a
    question (1.0-1.15 s);
  - pacing: a step's done moment waits until the spirit stops talking. A queued line whose deed is already done is
    skipped (e.g. putting the campfire out during the hello skips both campfire lines), and a playing line is never
    cut. Reactions: the first spray ("Too fiddly?"), the gem topped up, the sheep catching fire. Reminders: after 8-10 s
    of silence with nothing done, at most two at the campfire and one at the pump and the sheep
    (`EmberdeepSpiritDirector`);
  - sound: the voice takes the SOUND volume and ducks every other sound to 60% while it speaks.
  - Levels: the first-time ghost hints stay as they are. Plan-phase intros by the same spirit (owner, 2026-11-22):
    - water towers on TOWER HILL, wind on WINDY RIDGE, the owner's own script; the Rain Fan on GREAT PASTURE, three
      lines in a row (draft script v3, 2026-12-03);
    - each plays once per campaign when that level's Plan starts (time is frozen, so the line always finishes). While
      it plays the board greys out round its subject (the tray's tower, the weathervane; the fan's subject is the
      player's hands, so the whole board), the rim strip and the bell stand down, and the PLAN card and the tower tip
      wait for its end;
    - recorded lines need their clip (a missing one never plays: ship-safe). The fan's drafted lines play as subtitles
      until the owner records them (owner's playtest 2026-12-05, T2): timed on their text (2.5 words a second, a card
      at least 1.6 s), no voice, nothing ducks, and the orb pulses gently with the cards. A recording, once imported,
      voices and times them (`EmberdeepSpiritLine.FitTo`);
    - the orb hovers over the board's back corner on the water-hand side, clear of the PLAN card at the top of the view
      (`FireRescueGame.Spirit.cs`, `EmberdeepPlanSpirit`).
  - **Once per campaign** (owner's playtest 2026-12-05, T1; was once per install). The owner "reinstalled" and had no
    tower / wind lessons: Build and Run installs with `adb install -r`, which keeps PlayerPrefs, and every lesson was
    once per install. Now:
    - NEW GAME (the camp's button; `EmberdeepFirstHints.NewCampaign`, at the press, before the first-play question)
      brings back the Plan intros, the tower tip and the first-time ghost hints. A camp tutorial started from the
      first-play question then retires the moves it teaches, as before;
    - CONTINUE keeps them done; SHOW HINTS and How to play bring them back too (as before);
    - the first-play question (NEW HERE?) stays once per install;
    - internal `EmberdeepSession.NewExpedition` calls (tests, dev jumps) leave them alone.
  - Camp pump: in the tutorial it stays hidden until the spirit has finished the pump lines, then rises in, and stays
    for the rest of the tutorial. The gem refills by itself in the intro and campfire steps.
  - The gem in the spotlight (owner's playtest 2026-12-05): while the spirit introduces the gem ("See that blue gem on
    the back of your hand?", and "Then press the gem..."), the island takes the Plan look's chalk grade (§6; .6, eased in
    over .35 s; the colour floods back out from the island's middle over .9 s when the line ends) and the gem keeps its
    colour (stone, brass and leather), breathing (~.8 Hz) in a soft cyan halo. No ghost hand for it
    (`EmberdeepCampPlay` gem spotlight).
- While it runs, the sign shrinks to a small plank at the top of its posts: three step chips and SKIP in one row, far
  above the aiming line to the island (headset test 3, 2026-11-22: aiming palm water at the campfire raised the menu
  ray). Water comes first at camp: a water hand with its open palm aimed at the island gets a menu ray only on a direct
  button hit, and the near-sign ray reach shrinks from 8 cm to 3 cm during the tutorial.
- Camp sheep can be petted any time and react as rescued animals do (§4.7: a random Jump, Spin, Bounce, Roll or
  Clicked). In a level, petting waits until every fire is out (not in Plan, not in the fight).
- Camp water follows the fireground's rule (§3.2, owner 2026-12-05): palm water flies through the campfire (its logs, up
  to its flames), the sapling (trunk and crown, + its flames) and the sheep, and waters each once on its way to the
  ground; its splash (9 cm) reaches a fire along its column, from the ground up to its flames or crown top. So water
  on the root, the trunk or the crown counts (it used to stop only on a small ball at crown height). The aim's
  prediction flies the same way.
- The campfire relights by itself 6 s after going out at the idle camp only. While How to play runs it stays out
  (owner's playtest 2026-12-05: it relit again and again under the pet step); only the tutorial relights it, as the
  sheep step starts (the spark comes from it).
- The menu board's orb socket holds the hand's own gem (the art kit's crystal: stone and brass setting, full, gently
  pulsing, turned to the seated eye) instead of the painted water (owner's playtest 2026-12-05). Other boards keep the
  painted orb; the finale still glows the socket (`EmberdeepCamp.MenuGem`).
- **Finale** (owner item 11, 2026-12-03: an end celebration with the spirit, in the camp at night). Beating the last
  level (EMBERDEEP, `StageCount-1`) returns to camp after the results, and the camp opens on the finale instead of the
  credits (`EmberdeepCamp.Finale.cs`, `EmberdeepFinaleFlow`, `EmberdeepCampFinaleView`):
  - the sign folds to the tutorial's plank, EMBERDEEP centred on it (owner's playtest 2026-12-05, item 4; it sat left of
    centre); night falls over ~2.4 s from the last level's dusk (§8.1): a night sky in the window (stars, a
    moon set off the window's forward), a moonlit grade on the island, the campfire's and two post lanterns' warm glow,
    fireflies. No extra lights, passes or textures: shader globals behind a uniform branch, one FX draw;
  - the spirit drifts in from the trees behind the sign and says five lines (`end.arrive`, `end.sheep`, `end.praise`,
    `end.warn`, `end.credits`; draft text in script v3 B until the owner records them). With no clip a line shows its
    subtitles for its reading time (2.5 words a second); a recorded clip drives the timing (`EmberdeepSpiritLine.FitTo`);
  - as `end.sheep` starts, the saved flock pops in round the camp: one sheep per sheep saved over the run (each level's
    best), at least 3, at most 8; pettable as at camp. They dance for ~4-6 s, then wander (owner's playtest 2026-12-05,
    item 5: "scatter the sheep around the camp a bit, have them wandering around"; they overlapped on 8 fixed spots)
    (`EmberdeepFinaleFlock`):
    - each sheep has its own patch of open moss, nearest the player first: 2 on the strip between the front log and the
      island's edge (the only ground in a seated arm's reach; side-on, they shuffle along it, and cannot turn round
      there), 1 just behind the fire (a flock of 3 is these), then the tent clearing, by the side log, and the meadow
      toward the trees (middle, left, right);
    - in its patch a sheep grazes (head down), turns on the spot, walks to a new spot (an amble: ~4 cm/s at camp scale),
      looks round, now and then does a little jig; it faces the way it walks. A pat stops it for a moment;
    - never overlapping: each body (a capsule along its heading, measured on the sheep kit) keeps 8 mm (.03 island
      units) from every other body, dancers' sway included; never through the tent, the fire, the logs, the crate, the
      rock, the fern, the sapling or the stumps (their footprints measured on the kit's meshes below a sheep's height),
      and its hooves always on the flat moss or the path stones (not in the rim's rocks, flowers or mounds). Every step
      and turn is checked before it is taken;
  - SKIP on the plank once the first line has been said (a narrower pill at the plank's right end, clear of the
    title); it, or the end of the last line, rolls the credits headed FOREST SAVED, still at night; THANK YOU at the end;
  - BACK brings the day and the two camp sheep back. CREDITS from the menu stays CREDITS, by day.
  - The credits heading is right from the first frame the page shows (owner's playtest 2026-12-05, item 1: CREDITS from
    the menu after the victory's credits flashed the old heading): the page is built, its heading set and localized
    before it shows (the first open showed the English heading in the fallback font for up to .25 s).
  - Dev: F9 on the camp's main page (editor and development builds).

## 10. Options

- **Play area height** (slider) and **distance** (slider).
  - Every continuous option is a drag slider (headset test 3, 2026-11-22), on the camp settings page and the pause
    panel: pinch the knob or the track with the ray (or touch it with a fingertip, when in reach) and drag. The value
    follows live (the board re-places as you drag), snaps to whole cm (volume: 5%), and is saved on release. The -/+
    ends stay as nudges.
  - Paired choices (Flat / Tilted, Left / Right) show the current one as a lit gold tile and the other muted, not an
    underline.
  - These fine-tune the shrunk board's default placement (§5, Reach).
  - Default -14 cm / +22 cm, tilted (headset test 2: -14 / +6; test 4: +12, tilted; owner's playtest 2026-12-05: +10
    more). The readouts show the offset from the default, so it reads 0 cm. Range: height -35..+15 cm (board top 21-71 cm
    under the eye; the floor guard holds the top 45 cm over the floor), distance -15..+40 cm (front row 25-80 cm). The far
    end is for an overview; the default's back-row tiles already need a seated lean.
  - **Flat / Tilted** (default Tilted since headset test 4; 2026-11-22, for players whose headset is too heavy to look down for long). Tilted
    pitches the whole board 30° (*tune*) toward the player about the front row: the near rows stay at hand height, the
    back rises (4th row +14 cm) and faces the eye. Things struck by a real hand (pump, start bell) stay upright in the
    world; everything else follows the board.
  - Back-row visibility comes from the shallower field plus §4.1 and §4.6.
- **Water hand:** Right (default since 2026-12-05) or Left.
- **Volume:** music and sound effects, separately.
- **Recenter:** already exists.
- **Show hints** (camp settings, 2026-11-22): brings the first-time hand hints back (and the Plan intros and the tower
  tip); dimmed while none was used up. NEW GAME does the same (once per campaign, §9).
- **Where:** the camp's Settings page, and in a level the same settings on the SETTINGS panel (owner's playtest round 2,
  2026-12-05; §11b). The pause panel keeps height, distance and tilt.

## 11. Cut / out of scope

- The spells (Water Bolt, Rain Fan, Water Orb) leave the game flow. Their code stays behind
  `EmberdeepSession.PlaytestAllSpells`. 2026-12-03: the Rain Fan is back from the gem (§3.8).
- Embers: unreadable at board scale.
- Tilting the board.
- Altar basin, hand dip, station tiers (lever, rotary, button), per-spell crystals, tool tuning upgrades.
- The legacy FireRescue tool flow (`goddessTutorial:false`) stays untouched.

## 11b. In-game UI: layout A, board rim (picked 2026-11-21)

Mockups: https://claude.ai/artifact/DE2u8hpffi4sZPBHpgPpH6 (owner-only until shared). All copy on them is
placeholder until the text pass.

- **Rules for every screen:**
  - No sentences during a fight.
  - Banners are 1-2 words.
  - Buttons are icons with targets of at least 3 cm.
  - **The ray exists only between levels.** In Plan and Fight, everything is done by hand on the board.
- **During a fight there is no panel at all.**
  - The board's front rim (the plinth face toward the player) carries three readouts:
    - sheep: one icon each, coloured saved / on fire / waiting;
    - the burn meter: charred trees against the limit;
    - the plane charge ring.
  - The gem is the water meter (§3.1).
  - The strip counts losses on both planks (owner's playtest round 2, 2026-12-05): a sheep icon stays cream while the
    sheep is alive (waiting, running or saved), flares while it burns and goes dark when it is lost; there is no green
    "saved" tint. The burn meter is unchanged. The results panel still counts the saved sheep.
  - Pause is a wooden token on the rim corner that you poke with a finger. It pauses from the bell's countdown on
    (pause panel: Resume, Retry, Camp, Recenter, board placement). A hand carrying a piece or drawing a line never pokes it.
- **Plan:**
  - The same token shows a back arrow (owner's playtest 2026-12-05, F1; Plan time is frozen, so there is nothing to
    pause). Poking it opens the level select on this level, with the board left in Plan behind the carousel:
    - Play on the same card returns to the board as it was (pieces set stay set);
    - another card lays that level out;
    - Camp goes to the camp.
    - A piece in hand goes back to the tray, and a line being drawn ends where the finger was.
    - A spirit line cut mid-speech is not counted as heard and plays again with the next Plan.
    - Desktop: Esc / P is the token, and Esc on that level select returns to the board.
    - Recenter and the board placement rows are on the pause panel and on the SETTINGS panel (from this level select,
      below).
  - the time-stopped look (§6);
  - dashed ember rings on the next trees to catch;
  - a piece tray beside the board on its right (fixed, whichever hand holds the water);
  - a placement ghost showing the drop cell and the tower's rain radius;
  - a bell that you strike to start (the same fist move as the pump), floating over the field's front third but never
    more than 30 cm ahead of the seated eye (`EmberdeepRimHud.BellAhead`, round 3, 2026-12-05: the front third still put
    its knob ~55 cm out, ~7 cm farther than round 1 because the board moved 10 cm; like the pump it is seat-anchored now,
    so from the default seat it hangs over the plinth's front lip, in front of the field, whatever DISTANCE says;
    2026-12-06, "still too far": that 40 cm was measured along the tilted board's own axis, ~50 cm flat in the world; now
    30 cm, flat in the world, and BellAsideNear 21 cm toward the water hand off the vane's line);
  - the PLAN card (headset test 4): PLAN and the prompt line at the top of the view, ~1 m out over the far side of the
    board and 3.5 deg over eye level (clear above the weathervane's rooster), 1.4x the old card's size, until the bell (round 3, 2026-12-05: it opened over the
    tray and shrank into a tag on its front edge; the owner wanted it bigger and "not shrink to the bottom ... to the
    top"; `EmberdeepPlanBanner`). The tower tip waits 3 s after it opens.
  - (The rim hourglass is gone, 2026-12-05: decoration only, it ran out with the countdown that the bell already shows.)
- **First-time hints:** a ghost hand plays the move on the player's own hand or object, with pips that count down.
  Shown the first 2 times per action, then not again in that campaign (NEW GAME brings them back, §9). This replaces
  every tutorial text line.
  - **The ghost hand is the player's own hand** (owner's playtest 2026-12-05, round 2): every tutorial hand (these
    hints incl. the Rain Fan, the camp's HOW TO PLAY, the palm and spell lessons, station tutorials, shop previews) is
    a render-only copy of the rig hand the player sees (Quest: Meta's hand mesh; PICO: the same mesh, PicoHandFit),
    posed by the demo and never tracked, in a see-through ice-blue glove (`EmberdeepGhostHand`, depth pre-pass + blend,
    body alpha .4, brighter rim, a faint added glow so it reads on the bright daylight board, the wrist fading out).
    With no rig hand (EditMode, the bot) it falls back to the capsule hand. All demo hands are real anatomy: the gem
    hand is authored left and the free hand right, so the water hint mirrors for a right water hand and the pump fist
    mirrors for a left free hand.
  - **Touching the gem:** the gem hand points forward, palm down, its crystal on the back. The other hand comes in
    from the gem hand's thumb side and above, crosses it at ~90 degrees with its fingers pitched ~30 degrees down, and
    presses its index pad down on the crystal like tapping a wristwatch; the water runs from the gem hand's palm while
    the finger holds, and stops when it lifts (`EmberdeepInteractionDemo` Goddess: fireground hint, camp HOW TO PLAY,
    palm lesson, shop preview).
- **Cleared / Lost:**
  - A one-word banner appears over the board (workstream B).
  - A results panel rises behind the board: stars, sheep, coins.
  - Cleared: Next is the big button, Retry and Upgrades are small.
  - Lost: Retry is the big button, Camp is small. The rim's burn meter glows full so the reason is visible.
- **Level select:**
  - a card carousel above the next level's dimmed board;
  - slap left or right with an open hand to browse;
  - ray-pinch Play;
  - each card shows the level number, name, stars, and a chip for what the level introduces;
  - Camp and Upgrades as small icon buttons.
  - It opens from the results' Next, from the Plan token (above), and from the camp's Continue.
- **Settings in a level** (owner's playtest round 2, 2026-12-05): a small SETTINGS button (a gear) at the right end of the
  results panel's button row and on the level select left of Camp opens the camp's settings: height, distance, tilt, water hand,
  music, sound, Recenter, Show hints. Every value applies live (the board re-places under the panel, which holds still;
  the gem and the pump swap with the water hand) and is saved as on the camp page. Back returns to the results or the
  level select it came from. It stands where the upgrades page does; while it is open the board is frozen, the ray is on,
  the board dims as under the pause panel, and the rim and the weathervane stand down.
- **Continue (camp)** never lands on a results screen (owner's playtest 2026-12-05, C1; `EmberdeepSession.ContinueLevel`,
  `FireRescueGame.ResumeRun`). A run left between levels opens on the level select, with that level laid out in Plan
  behind the carousel, as Next leaves it:
  - cleared: the next level;
  - the game won: the first level under three stars, else the last level (the victory credits don't play again);
  - lost: that level.
  - Nothing is paid twice: the clear already paid its coins and stars, and each sheep pays once.
  - A run left in Plan, or mid-fight through the pause panel's Camp, resumes as it was.
  - **After a relaunch** (owner item 8, LEVELDATA 2026-12-05): the campaign is saved to disk by level id at every level
    boundary (a level laid out, results, a purchase; never mid-fight), so CONTINUE shows on the next launch and lands
    the same way. A level left in Plan or mid-fight comes back as that level in Plan. NEW GAME deletes the save; a
    missing or bad save means NEW GAME only (`EmberdeepSave`, `Docs/Emberdeep/LevelData.md`).
- **Upgrades:** 4 tiles (gem, pump, slot, tower). Each has one word, one number and a price. Tiles you can't afford
  are greyed out.
  - Headset test 3 (2026-11-22): each tile shows a still picture of its model (rendered once, offscreen), not a
    turning 3D model. Pointing at SLOT or TOWER swaps to a picture of the change.
  - While at least one upgrade is affordable, the UPGRADES buttons (results, level select) carry a pulsing yellow star.
- **Tilted board:** every between-level panel also clears the tilted board's raised top edge as seen from the seat
  (the panels go up to just under eye level; a flat board is unchanged).

## 12. Work split

All work happens in one Plastic workspace with one Unity editor, so sessions are separated only by which files they
own.

- Run at most 3 code sessions at once, and only one Play or test run at a time.
- Keep every edit compiling.
- `FireRescueGame.cs` is split by region:
  - C: trees;
  - L1: water stations and pump;
  - U: dashboard;
  - O: arena placement.
  Re-read it before every edit and keep edits small.

**Wave 1: start now**

| ID | Work | Owns |
|---|---|---|
| A | Ray origin at the thumb-index web (虎口) + menu snap | `EmberdeepHandRay`, `EmberdeepHandRayMenu`, `EmberdeepGazePinch`, the aim parts of `MetaShadowPlayer.cs` |
| L1 | Water loop, all of §3 (critical path) | `FireRun.Magic/Spells`, `FireRescueGame.Magic/Spells/Water`, `EmberdeepManaCrystal`, `EmberdeepPalmAimVfx`, `EmberdeepPalmGesture`, `EmberdeepWaterStationView`, `EmberdeepWaterSupply`, `EmberdeepRefillInteraction`, `EmberdeepRefillTutorial`, `EmberdeepLeverStroke`, `FirePumpGesture`, `EmberdeepSpellVfx`, and the station/pump lines of `FireRescueGame.cs` |
| C | Readability, §4.6 | `FireRescueVfx`, the tree build and refresh regions of `FireRescueGame.cs`, the tree material/shader, a new readout file |
| B | Sheep audio, petting + boing, outcome moments (§2 step 3, §4.5), camp prop overlap | sheep files, `FireRun.Animals`, `FireRescueGame.Animals`, `FireFeedback`, a new outcome view, `EmberdeepCamp` (.cs/.unity), `EmberdeepCraftDetails` |

UI mockups: done. The owner picked layout A (§11b).

Status, 2026-11-21:
- Wave 1: L1, C and B are done, not checked in. A local backup is in `.agents/local/snapshots/emberdeep-wave1-2026-11-21`.
- A hasn't started.
- Wave 2: L2, U, A and O are done, not checked in, not tested on a headset. The rim strip now sits ~75° below the eye
  (O's measurement). If it doesn't read on a headset, move the readouts to the board's back edge (~37°).
- Wave 3: L3 and T are done, not checked in, not tested on a headset.
- Wave 4: LV's first pass is done (six authored levels, §8), not checked in, not tested on a headset.
- Wave 4: LV (level content, first pass) and X (text pass) are running in parallel. LV adds no strings; X owns all
  text, including level names. X's first pass is done, not checked in: §13 plus `Docs/Emberdeep/TextPass.md` for
  review.

**Wave 2**

| ID | Work | After | Owns |
|---|---|---|---|
| L2 | Board sim: §4.1-4.4 (grass, wind, wetness, forecast) | C | `FireRun.cs` sim, tree build (grass), `FireRescueVfx` (grass fire), new wind and weathervane files |
| L3 | Pieces (§5) + Plan phase and look (§6) | L2, O | new piece files, `FireDiorama`, `FireRun.Preparation`, `FireRescueGame.Preparation` |
| U | In-game UI pass, layout A (§11b) | L1; alongside L3 | the dashboard part of `FireRescueGame.cs`, `.Shop`, `.Tutorials`, `EmberdeepHudPose/MenuPose/ForestUi` |
| O | Board shrink (§5, Reach) + options (§10) | B, C, L2 | `FireMiniature.cs` placement, the field generator in `FireRun.cs` (rows/columns), island/plinth size, the `EmberdeepCamp` settings page |

**Wave 3**

| ID | Work | After | Owns |
|---|---|---|---|
| T | Camp tutorial (§9) + stage cut from 8 to 6 | L1, B | camp files, the `FireRun.Magic` stage tables |
| LV | Level content, §8 | L2, L3 | level data |
| X | Text pass | everything else | all strings + `Localization/Translations.tsv` (phrase-matched, so one owner) |

## 13. Text voice (workstream X, 2026-11-21)

The player reads in a headset, often mid-move. Text should read like a shipped game's: plain, short, and the same
word for the same thing every time. The review table for the first pass is `Docs/Emberdeep/TextPass.md`.

**Rules**

1. **Short and concrete.** Name the thing or the move, not the system behind it.
2. **Two kinds of text.**
   - *Labels* (buttons, banners, chips, tiles, page titles): CAPS, 1-2 words, no punctuation except `?` on a
     question.
   - *Prompts* (menu only, never in a fight): sentence case, one short sentence. Use a full stop only when there are
     two sentences.
   - *Spirit subtitles* (camp tutorial voice-over only, §9): the owner's spoken lines, word for word, in the
     character's voice. The banned-word list is for UI text, not dialogue. Lines that name a move still use the
     glossary nouns (gem, palm water, pump), so the zh cards match the game's terms.
3. **Buttons are verbs or places:** PLAY, RETRY, NEXT, CAMP, BACK, RESUME, SKIP, QUIT, CANCEL.
4. **Banners are 1-2 words:** FIRE OUT, FOREST SAVED, FOREST LOST.
5. **In a fight, no sentences.** A pop-up is at most a word and a number: SAVED +15, CHAIN x3, CABIN LOST.
6. **Level names are place names** (§13 table), never jargon.
7. **Banned words.**
   - Jargon: incident, sector, expedition, first response, deploy, mission, objective, showcase, gear.
   - AI tells: embark, journey, adventure, unleash, master, dive in, "let's", "ready to …?".
   - Tics: stacked em dashes, exclamation marks, Title Case On Every Word.
8. **One fixed noun per thing** (glossary below). Never a synonym: no crystal, mana or orb for the gem; no well,
   hydrant or station for the pump; no tank for the tower.
9. **Numbers:** counts as `3/5`, units only where they are not obvious (`+2 cm`, `80%`).
10. **zh-Hans** reads natural, not literal. Match the tone, and keep labels as short as the English (2-4 characters
    for a button). No 请 on buttons; full-width punctuation in prompts, none on labels.
11. **Adding a string:** add its `en` → `zh-Hans` row to `Localization/Translations.tsv` in the same change and rebuild
    the tables (`EmberdeepLocalizationBuilder.RebuildTables`). Text is phrase-matched, so a changed English string with
    no row shows English in zh.

**Glossary**

| en | zh-Hans | What it is |
|---|---|---|
| gem | 宝石 | the water store on the back of the water hand |
| palm water | 掌心水 | the spray from the open palm |
| water hand | 喷水手 | the hand that aims (option: LEFT / RIGHT) |
| pump | 水泵 | hammered with a fist to refill the gem |
| tower | 水塔 | piece: rains once when fire comes near |
| excavator | 挖掘机 | piece: digs a firebreak line |
| plane | 飞机 | piece: earned in a fight, drops water on a strip |
| tray | 托盘 | where the pieces wait beside the board |
| board | 沙盘 | the miniature forest (not on screen yet) |
| sheep | 小羊 | |
| cabin | 小屋 | |
| camp | 营地 | the menu island |
| level | 关 (第 3 关) | one of the 10 stages |
| coins, stars | 金币, 星 | |
| upgrades | 升级 | |
| wind, grass | 风 (chip: 风向), 草 | |

**Level names**

| Stage | Teaches (§8) | en | zh-Hans |
|---|---|---|---|
| 1 | palm water, sheep | CLOVER MEADOW | 三叶草甸 |
| 2 | the pump | WELL HOLLOW | 老井坳 |
| 3 | towers, Plan | TOWER HILL | 水塔岗 |
| 4 | wind | WINDY RIDGE | 大风岭 |
| 5 | grass, excavator | HAYFIELD | 干草坡 |
| 6 | river and rock firebreaks | STONE FORD | 石滩渡 |
| 7 | the Rain Fan | GREAT PASTURE | 大牧场 |
| 8 | the fan on a flock | FERN SLOPE | 蕨坡 |
| 9 | everything in a gale | STORM VALE | 风暴谷 |
| 10 | everything (finale) | EMBERDEEP | 余烬深林 |
