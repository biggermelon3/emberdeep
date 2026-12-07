# Staged generator change: closed, non-overlapping glove cuff and crystal

`EmberdeepArtV5Assets.py` here replaces `Tools/EmberdeepArtV5Assets.py` (Tools/ is edit-protected for
Claude). It is `Docs/Emberdeep/GeneratorUpdate-20261205/EmberdeepArtV5Assets.py` (18:46 version, staged by
another session) with only its "guardian gloves" section (EDV2_GloveCuff and EDV2_Crystal) replaced, so
copy this V5 file instead of that folder's one; that folder's BuildEmberdeepArtV4.py is fine to use.
Built with that builder, it reproduces the installed cuff and crystal FBX exactly (geometry, winding,
material slots). If that staged update changes again, re-merge: take its file and swap in this
gloves section (from `# ---- guardian gloves` up to `# ---- sheep`).

The FBX files already in `Assets/FireRescue/ArtV2/Models/` (EDV2_GloveCuff.fbx, EDV2_Crystal.fbx) were
built from this file with Blender 4.0, building only those two assets and keeping the shipped object
names (`Hardware.004`), so the prefabs' per-slot materials still apply.

What changed
- Every part is a closed solid with outward winding (the sleeve, strap, piping and sole used to be
  open single-sided tubes and discs, so they were see-through from behind).
- No two parts intersect: the stacked cuff layers are offsets of one tapered ellipse family with a
  0.2-0.3 mm gap; the fleece is one torus of eleven puffs instead of 11 overlapping blobs; the brass
  stud and bars sit 0.3 mm off the strap; the crystal's leaves are thin solids instead of double
  sheets; the gem sits on its bed instead of sunk into the patch.
- Nothing intersects the SDK hand (OpenXR left hand, bind pose): the sleeve's inner wall clears the
  wrist by >= 1.2 mm, and the crystal's cream patch is moulded to the back of the hand (>= 0.24 mm gap)
  with the gem and setting tilted 5.7 degrees to follow it.

After copying it into Tools/, `blender --background --python Tools/BuildEmberdeepArtV4.py` (Blender 4.3)
rebuilds the whole kit and refreshes ArtSource/EmberdeepV3/ArtV4-Manifest.json, which still lists the
old triangle counts for these two assets (cuff 1696 -> 5080, crystal 488 -> 1396).
