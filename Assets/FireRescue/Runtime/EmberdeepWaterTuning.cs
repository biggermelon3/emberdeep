namespace FireRescue
{
    // Every *tune* value of the water loop (LoopSpec §3) in one place. Distances are real
    // metres (hands, pump, gem); radii marked "forest" are diorama units (x FireMiniature.Scale).
    public static class EmberdeepWaterTuning
    {
        // §3.1 / §3.2 The gem on the back of the water hand is the only water store.
        // Owner 2026-11-28: 40 -> 60 (a whole-number start a bit over +30%). The camp gem shares it.
        public const float GemCapacity=60;            // level 0
        public const float GemCapacityPerLevel=20;    // each GODDESS HAND upgrade
        public const float GemFlow=14;                // units/s while spraying (FireRun.MagicFlow)
        public const float GemScale=1.25f;            // visual size of the crystal kit
        // §3.3 Passive refill: only while not spraying, after a short wait.
        public const float PassiveDelaySeconds=1.5f;
        public const float PassivePerSecond=2.5f;     // ~1/3 of steady pumping
        // §7 REFILL upgrade (owner 2026-12-03, ember-fan): the passive refill's rate and wait per level, [0] = base. Fireground
        // only (FireRun.PassiveRate/PassiveDelay); the camp keeps the base. Same prices as the pump: the two are rival paths
        // (pump: hands busy, fast; refill: hands free, pairs with the Rain Fan). Balance gate: EmberdeepUpgradePathTests.
        // First tune 5/7/9 (owner's start 3.5/5/7): at 3.5 the refill-only players' median sat on WELL HOLLOW's par (60 s,
        // 6/9 within par); 5 clears it 9/9 (FAN-refill.md has the table). Final tune: LEVELS, over the 10 levels.
        public static readonly float[] RefillPerSecond={PassivePerSecond,5,7,9};
        public static readonly float[] RefillDelaySeconds={PassiveDelaySeconds,1.25f,1.1f,1f};
        public static readonly int[] RefillPrices={60,140,260};
        // §3.4 Fist-hammer pump.
        // Forest units, mirrored to the water-hand side. Beside the compact board's front corner (workstream O,
        // EmberdeepBoardLayout: was 3.3/.2/.4 on the old deep board).
        public const float PumpSideX=EmberdeepBoardLayout.PumpSideX, PumpHeight=EmberdeepBoardLayout.PumpHeight, PumpForward=EmberdeepBoardLayout.PumpForward;
        // Headset test 2026-11-22: hammering with the water hand turns the gem away from the eye. The pump stands on the
        // FREE-hand side, so the natural strike is the free fist while the gem stays in view (either hand still strikes).
        public static bool PumpLeft(bool waterLeft)=>!waterLeft;
        public static float PumpSide(bool waterLeft)=>PumpLeft(waterLeft)?-1:1;
        public const float StrikeWater=4;            // units per accepted strike
        public const float OnBeatWater=7;             // units per strike inside the rhythm window
        public const float StrikeSpeed=.55f;          // m/s, minimum downward fist speed at the cap
        public const float StrikeClosure=.55f;        // 0 open .. 1 fist; below this the hand is not a fist
        public const float StrikeRadius=.075f;        // m, horizontal reach around the cap centre
        // Flat-hand slap (owner 2026-11-28), EmberdeepFistHammer: an open-ish hand, palm facing down.
        public const float SlapClosure=.45f;          // at most this closure (0 open .. 1 fist)
        public const float SlapFacing=.5f;            // palm normal . down at least this (within 60 deg of straight down)
        public const float SlapRadius=.09f;           // m, a palm is wider than a fist
        public const float StrikeContactHeight=.035f; // m above the cap top where the fist meets it
        public const float RearmHeight=.10f;          // m above the cap top before the next strike
        public const float SpeedSmoothingSeconds=.03f;// fist velocity filter (tracking jitter)
        public const float PlungerTravel=.028f;       // m the cap sinks on a strike (visual only)
        public const float SplashFlightSeconds=.30f;  // spout to gem
        // §3.4 Rhythm bonus. Flip RhythmEnabledDefault (or the dev key) to feel-test without it.
        public const bool RhythmEnabledDefault=true;
        public static bool RhythmEnabled=RhythmEnabledDefault;
        public const float BeatSeconds=.55f;
        public const float BeatWindowSeconds=.11f;    // +/- around each beat
        public const float RhythmSessionSeconds=1.4f; // no strike for this long ends the beat
        // The ONE rhythm cue (headset test 2026-11-22: three "hit now" signals confused): a ring shrinks onto a fixed
        // target ring around the cap and meets it on the beat. Radii in cap radii. After a strike the target ring flashes
        // for StrikeFlashSeconds as feedback only: gold on the beat, rust off it, pale on the strike that starts a beat.
        public const float BeatTargetRing=1.2f, BeatApproachRing=2.6f;
        public const float StrikeFlashSeconds=.22f;
        // §3.7 Aim indicator.
        public const float ArcWidth=.0065f;           // m, ribbon from palm to where the water lands
        // Playtest 2026-11-22 ("two curves, one water, one aim; can't read where it lands"): while palm water flows the
        // stream itself is the curve, so the aim arc (ribbon, core and its motes) is hidden; the landing marker and the
        // splash circle stay. ArcCastingAlpha > 0 brings the arc back while casting (EmberdeepPalmAimVfx.ShowAim).
        // Owner 2026-12-03: no crown or sheep aim rings (the CrownRing* constants are gone).
        public const float ArcAlpha=.62f, ArcCastingAlpha=0;
        public const float ImpactMarkerRadius=.012f;  // m
    }
}
