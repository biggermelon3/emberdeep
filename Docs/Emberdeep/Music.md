# Emberdeep music

Picked by the owner on 2026-12-06. `EmberdeepMusic` (Runtime/EmberdeepMusic.cs) plays them from
`Assets/FireRescue/Resources/EmberdeepMusic/`. The camp credits page shows the credit lines
(`EmberdeepCamp.MusicCredit`).

| Use | File | Track | Author | Licence | Source |
|---|---|---|---|---|---|
| Camp / main menu | `menu_minstrel_dance.wav` | "Medieval: Minstrel Dance" (the author's loop version, 56.3 s) | RandomMind | CC0 (credit appreciated, not required) | https://opengameart.org/content/medieval-minstrel-dance |
| Levels (fire scene) | `level_thatched_villagers.wav` | "Thatched Villagers" (95 bpm, the author marks it loopable; cut to 245.1 s) | Kevin MacLeod | CC BY 4.0 (credit required) | https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1100720 |
| Night finale + its credits | `finale_enchanted_festival.wav` | "Enchanted Festival" (the author's loop version, 102.5 s) | Matthew Pablo | CC BY 3.0 (credit required) | https://opengameart.org/content/enchanted-festival |

Credit lines, as shown in the game:

> Music: "Minstrel Dance" by RandomMind (CC0), "Thatched Villagers" by Kevin MacLeod, incompetech.com (CC BY 4.0),
> "Enchanted Festival" by Matthew Pablo, matthewpablo.com (CC BY 3.0)

Kevin MacLeod's own long form, for a store page or a video description:

> "Thatched Villagers" Kevin MacLeod (incompetech.com). Licensed under Creative Commons: By Attribution 4.0 License,
> http://creativecommons.org/licenses/by/4.0/

## How each file was made

- **Minstrel Dance:** the author's 32-bit float loop WAV, converted to 16-bit PCM. The samples and length are unchanged, so the
  loop point is the same.
- **Enchanted Festival:** the zip's loop WAV, as shipped.
- **Thatched Villagers:** cut from the 320 kbps MP3 (48 kHz), decoded to 16-bit PCM.
  - The cut starts at 0.020 s (the first downbeat) and lasts 245.100 s, which is 97 bars at the onset-fitted 94.98 bpm.
  - The 0.04 s left after the cut is MP3 padding; it was dropped.
  - 3 ms fades at each end keep the join click-free.

## Levels (balanced 2026-12-06)

| Track | Integrated | Short-term p90 | Short-term max | Gain |
|---|---|---|---|---|
| Menu | -12.5 LUFS | -11.7 | -11.4 | .30 |
| Levels | -12.4 LUFS | -10.4 | -9.4 | .258 |
| Finale | -12.5 LUFS | -11.1 | -10.2 | .28 |

- The gains bring each loop's busier passages (short-term p90) to -22.2 LUFS at full MUSIC, or -24 at the .8 default.
- That is about 6 dB under the spirit's voice (-18 LUFS). The voice's duck (.6) lowers the music further while the spirit
  talks.
- To move all the music up or down, scale the three gains together.
