# Emberdeep animal sounds and models: sources and licences

The rescued animals (LoopSpec §4.7) each have one recorded call in their kit slot (`Resources/EmberdeepAnimals`, Voice).
The flock audio (`EmberdeepSheepAudio`) bakes every animal's calm call, burning reminder, catching-fire alarm, river cheer
and pet sound from that one call, as it always did from the sheep's bleat. Alarm and Pet slots are empty (baked).

## Calls in the build (`Assets/FireRescue/Art/Animals/<Kind>/<Kind>_Call.wav`)
Cut, filtered and levelled 2026-12-05: mono 44.1 kHz 16-bit, the loudest half of the call at the sheep bleat's level
(-36.7 dBFS RMS; the flock volumes are tuned on it), peaks -21 to -27 dBFS, 8 ms fade in, 40 ms fade out.

| Animal | Clip | Source | Licence | Cut |
|---|---|---|---|---|
| Sheep | `Resources/EmberdeepSheepBleat.ogg` | Wikimedia Commons, `File:Sheep_bleat.ogg`, Eviatar Bach | CC0 1.0 | (unchanged) |
| Hog | `Hog_Call.wav` | Freesound #442906 "pig oink" by qubodup (https://freesound.org/s/442906/), the HQ preview mp3; remixed from Jofae #352698, CC0 | CC0 1.0 | whole 0.74 s, high-pass 80 Hz |
| Jackrabbit | `Jackrabbit_Call.wav` | Wikimedia Commons `File:Rabbit_oinks_and_squeaks.wav` (Freesound #372075 by kessir) | CC0 1.0 | 11.76-12.07 s (one squeak), high-pass 250 Hz |
| Bear | `Bear_Call.wav` | US National Park Service, Denali "bear with cubs" (https://www.nps.gov/subjects/sound/sounds-bearcubs.htm) | Public domain (US federal work; credit "NPS" as courtesy) | 3.15-3.92 s (cub mewl), high-pass 110 Hz |
| Deer | `Deer_Call.wav` | Freesound #369795 fawn cry by motchka (https://freesound.org/s/369795/), the HQ preview mp3; a pitch-shifted lamb cry, its lamb source unnamed | CC0 1.0 | 3.50-4.36 s (middle cry), high-pass 150 Hz, low-pass 6.5 kHz |
| Raccoon | `Raccoon_Call.wav` | Freesound #616622 "120827 Raccoon, bark, screech, yelp, squeal, backyard, Toronto" by TRP (https://freesound.org/s/616622/), the HQ preview mp3 | CC0 1.0 | 5.27-6.02 s (the pulsed churr, a chitter), high-pass 250 Hz twice, peak -3 dBFS (swapped in 2026-12-06; was jnargus's CC BY 3.0 chatter) |

**Credit shown in game** (`EmberdeepCamp.SoundCredit`, credits page footnote): "Animal sounds: Freesound, Wikimedia
Commons, US National Park Service". Every call is CC0 or public domain since the raccoon swap (2026-12-06), so no line
is required; this one is a courtesy.

**Loudness** (2026-12-06): the recorded calls came in far under the sheep bleat, so `EmberdeepSheepAudio.Level` brings
every other kind's call to the bleat's loudness (BS.1770, `CallLoudness` -12.2 LUFS, soft clip at .95) before baking.

Doubts to know about:
- Raccoon (the old CC BY call, gone 2026-12-06): Commons had imported it from a YouTube upload with no licence review.
- Deer: motchka does not name the lamb recording the fawn cry was made from.
- Hog and deer come from Freesound's lossy HQ previews (the originals need a Freesound login); fine for short calls.

Downloaded but not used: SoundBible "3 Baby Cubs Grunt And Growl" (PD, credited to US Fish and Wildlife): one continuous
noisy bed with no separable call. `Baby_Raccoon_Chatter_2.flac` (CC BY 3.0, jnargus): a second take, noisier.

## Replacing a call
Drop a file under `Art/Animals/` (it imports mono, decompressed on load: `EmberdeepAnimalImport`) and set the kind's
Voice slot on `Resources/EmberdeepAnimals`. A short, single, clean call reads best (0.3-1 s). An empty Voice falls back
to a synthesized placeholder (`EmberdeepAnimalVoices`). Update this table and the in-game credit line if the licence
asks for credit.

## Models
Quirky Series v1.4 (Omabuarts Studio): Sheep, Hog, Jackrabbit, Bear, Deer, Raccoon, owner-supplied 2026-12-05 under the
owner's licence for the packs. Only the LOD1 model, the animation FBX and the palette texture of each are in the
project; the packs' demo scenes, scripts and shaders are not.
