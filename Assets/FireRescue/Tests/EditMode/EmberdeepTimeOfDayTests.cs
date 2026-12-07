using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using P=FireRescue.EmberdeepTimeOfDay.Period;

namespace FireRescue.Tests
{
    // LoopSpec §8.1 time of day (owner 2026-12-04, D4): the table covers every level, follows the owner's schedule, and the
    // day falls toward dusk the way the schedule says; the world shaders carry the board grade and the fires, readouts and
    // UI do not.
    public sealed class EmberdeepTimeOfDayTests
    {
        static readonly P[] Schedule={P.Morning,P.Morning,P.LateMorning,P.LateMorning,P.Afternoon,P.Afternoon,P.GoldenHour,P.GoldenHour,P.Sunset,P.Dusk};
        static EmberdeepTimeOfDay.Look Key(P period)=>EmberdeepTimeOfDay.Keys[(int)period];

        [Test] public void TheTableCoversEveryLevel()
        {
            Assert.AreEqual(EmberdeepLevels.Count,EmberdeepTimeOfDay.StageCount,"one hour per level");
            Assert.AreEqual(6,EmberdeepTimeOfDay.Keys.Length,"one key per period");
            for(int i=1;i<EmberdeepTimeOfDay.StageHours.Length;i++)Assert.Greater(EmberdeepTimeOfDay.StageHours[i],EmberdeepTimeOfDay.StageHours[i-1],"the clock only moves on");
            for(int i=1;i<EmberdeepTimeOfDay.Keys.Length;i++)Assert.Greater(EmberdeepTimeOfDay.Keys[i].Hour,EmberdeepTimeOfDay.Keys[i-1].Hour);
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var look=EmberdeepTimeOfDay.ForStage(stage);
                Assert.Greater(look.Intensity,.5f,"stage "+stage+" keeps a sun");Assert.That(look.Elevation,Is.InRange(8f,60f),"stage "+stage+": the sun lights the board from above");
                Assert.That(look.Shadow,Is.InRange(0f,1f));Assert.AreEqual(1,look.Grade.a,1e-5f,"stage "+stage+" is graded");
                foreach(var c in new[]{look.Sun,look.Ambient,look.Horizon,look.Zenith,look.Hills,look.CloudBase,look.CloudTop,look.Grade})
                    Assert.IsTrue(float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b) && c.r>=0 && c.g>=0 && c.b>=0,"stage "+stage);
            }
        }

        [Test] public void EveryLevelSitsInTheOwnersPeriod()
        {
            for(int stage=0;stage<Schedule.Length;stage++)
                Assert.AreEqual(Schedule[stage],EmberdeepTimeOfDay.PeriodFor(stage),"stage "+stage+" ("+FireRun.LevelNames[stage]+")");
            Assert.AreEqual(P.Morning,EmberdeepTimeOfDay.PeriodFor(-1),"no level played yet: the camp's morning");
            // The keyed stages are their keys exactly: the first level the morning, 9 the sunset, 10 the dusk.
            AssertSame(Key(P.Morning),EmberdeepTimeOfDay.ForStage(0));AssertSame(Key(P.Morning),EmberdeepTimeOfDay.ForStage(-1));
            AssertSame(Key(P.Sunset),EmberdeepTimeOfDay.ForStage(8));AssertSame(Key(P.Dusk),EmberdeepTimeOfDay.ForStage(9));
        }
        static void AssertSame(EmberdeepTimeOfDay.Look a,EmberdeepTimeOfDay.Look b)
        {
            Assert.AreEqual(a.Hour,b.Hour,1e-4f);Assert.AreEqual(a.Intensity,b.Intensity,1e-4f);Assert.AreEqual(a.Azimuth,b.Azimuth,1e-3f);
            Assert.AreEqual((Vector4)a.Grade,(Vector4)b.Grade);Assert.AreEqual((Vector4)a.Zenith,(Vector4)b.Zenith);
        }

        [Test] public void TheSunCrossesBehindTheSeatAndSinksTowardDusk()
        {
            static float Side(EmberdeepTimeOfDay.Look l)=>Mathf.Sin(l.Azimuth*Mathf.Deg2Rad);
            Assert.Greater(Side(Key(P.Morning)),.5f,"morning sun on the right");
            Assert.Less(Mathf.Cos(Key(P.LateMorning).Azimuth*Mathf.Deg2Rad),-.5f,"late morning behind the seat: the board's front is lit");
            foreach(var p in new[]{P.Afternoon,P.GoldenHour,P.Sunset,P.Dusk})Assert.Less(Side(Key(p)),-.3f,p+": the sun on the left");
            for(int i=1;i<EmberdeepTimeOfDay.Keys.Length;i++)Assert.Greater(EmberdeepTimeOfDay.Keys[i].Azimuth,EmberdeepTimeOfDay.Keys[i-1].Azimuth,"the shadows swing one way");
            Assert.Less(Key(P.GoldenHour).Elevation,Key(P.Afternoon).Elevation);Assert.Less(Key(P.Sunset).Elevation,Key(P.GoldenHour).Elevation,"the sun sinks");
            // Shadows: crisp by day, soft at dusk (the sun is down: a weak sky light).
            Assert.Less(Key(P.Dusk).Shadow,.3f);Assert.Greater(Key(P.Afternoon).Shadow,Key(P.Dusk).Shadow+.3f);
            // The old fixed lamp's direction is the frame's check: Euler(48,-35,0) = elevation 48, azimuth ~145 (behind right).
            var old=new EmberdeepTimeOfDay.Look{Elevation=47.7f,Azimuth=145.0f};
            Assert.Less(Vector3.Angle(Quaternion.Euler(48,-35,0)*Vector3.forward,EmberdeepTimeOfDay.SunRotation(old)*Vector3.forward),1f);
        }

        [Test] public void TheLightWarmsThenCoolsAndDimsToAReadableDusk()
        {
            var board=EmberdeepTimeOfDay.Keys.Select(k=>EmberdeepTimeOfDay.BoardBrightness(k)).ToArray();
            float day=Mathf.Max(board[(int)P.LateMorning],board[(int)P.Afternoon]);
            Assert.Less(board[(int)P.GoldenHour],board[(int)P.Afternoon]);Assert.Less(board[(int)P.Sunset],board[(int)P.GoldenHour]);
            Assert.Less(board[(int)P.Dusk],board[(int)P.Sunset],"dusk is the darkest level");
            Assert.Greater(board[(int)P.Dusk],day*.5f,"but still fully readable: over half the day's light");
            Assert.Greater(board[(int)P.Morning],day*.85f,"the morning is bright");
            // Warm at golden hour and sunset, cool at dusk: the grade and the sun.
            foreach(var p in new[]{P.GoldenHour,P.Sunset}){var g=Key(p).Grade;Assert.Greater(g.r,g.b+.15f,p+" grade warm");Assert.Greater(Key(p).Sun.r,Key(p).Sun.b+.3f,p+" sun warm");}
            var dusk=Key(P.Dusk);Assert.Greater(dusk.Grade.b,dusk.Grade.r+.15f,"dusk grade cool");Assert.Greater(dusk.Sun.b,dusk.Sun.r,"dusk light cool");
            // The sky: blue by day, warm at the horizon toward sunset, a deep blue zenith at dusk.
            Assert.Greater(Key(P.LateMorning).Zenith.b,Key(P.LateMorning).Zenith.r+.4f);
            Assert.Greater(Key(P.Sunset).Horizon.r,Key(P.Sunset).Horizon.b+.4f,"sunset horizon orange");
            Assert.Less(EmberdeepTimeOfDay.SkyBrightness(dusk),EmberdeepTimeOfDay.SkyBrightness(Key(P.Sunset))*.6f,"the sky darkens at dusk");
            Assert.Less(EmberdeepTimeOfDay.SkyBrightness(dusk),.4f);Assert.Greater(dusk.Zenith.b,dusk.Zenith.r*2,"blue hour");
            // The sun's glow: brightest at sunset, on the left from the afternoon on, low at golden hour and sunset; its disc
            // only while the sun is low and up.
            static float G(EmberdeepTimeOfDay.Look l)=>l.Glow.r+l.Glow.g+l.Glow.b;
            Assert.Greater(G(Key(P.Sunset)),G(Key(P.GoldenHour)));Assert.Greater(G(Key(P.GoldenHour)),G(Key(P.Afternoon))*2);
            Assert.Greater(Key(P.Morning).GlowAzimuth,0,"morning glow right");
            foreach(var p in new[]{P.Afternoon,P.GoldenHour,P.Sunset,P.Dusk})Assert.Less(Key(p).GlowAzimuth,0,p+" glow left");
            Assert.Less(Key(P.Sunset).GlowElevation,Key(P.GoldenHour).GlowElevation);
            foreach(var p in new[]{P.Morning,P.LateMorning,P.Afternoon,P.Dusk})Assert.AreEqual(0,Key(p).Glow.a,p+": no disc");
            Assert.Greater(Key(P.Sunset).Glow.a,.5f);Assert.Greater(Key(P.GoldenHour).Glow.a,0);
            // Hills and clouds darken into dusk.
            Assert.Less(dusk.Hills.g,.5f);Assert.Less(dusk.CloudTop.g,Key(P.Afternoon).CloudTop.g*.6f);
        }

        [Test] public void LooksBlendBetweenKeys()
        {
            var a=Key(P.GoldenHour);var b=Key(P.Sunset);var mid=EmberdeepTimeOfDay.Lerp(a,b,.5f);
            Assert.AreEqual((a.Intensity+b.Intensity)*.5f,mid.Intensity,1e-4f);Assert.AreEqual((a.Azimuth+b.Azimuth)*.5f,mid.Azimuth,1e-3f);
            AssertSame(a,EmberdeepTimeOfDay.Lerp(a,b,0));AssertSame(b,EmberdeepTimeOfDay.Lerp(a,b,1));
            var stage7=EmberdeepTimeOfDay.ForStage(7);
            Assert.That(stage7.Elevation,Is.InRange(b.Elevation,a.Elevation),"between golden hour and sunset");
        }

        // The grade contract (round notes 2026-12-04): world shaders carry it; flames, embers, heat bars, pins and UI do not.
        // The hex tiles shader is ember-hexfull's: it adds the same line, checked here once it is in.
        [Test] public void WorldShadersCarryTheGradeAndReadoutsDoNot()
        {
            const string line="lerp(color.rgb,color.rgb*_EmberdeepDayGrade.rgb,_EmberdeepDayGrade.a)";
            foreach(var name in new[]{"EmberdeepV2Surface","EmberdeepV2Creek","EmberdeepSheep"})
            {
                var text=ShaderText(name);
                StringAssert.Contains("float4 _EmberdeepDayGrade;",text,name+" declares the global");
                StringAssert.Contains(line,text.Replace(" ",""),name+" grades its lit colour");
                StringAssert.DoesNotContain("_EmberdeepDayGrade(",text,name+": a global, not a property");
            }
            foreach(var name in new[]{"EmberdeepV2Particles","FireRescueParticles","EmberdeepCampFlame","EmberdeepTreeReadout","EmberdeepForestUi","EmberdeepForestFrame",
                "EmberdeepForestCutout","EmberdeepTutorial","EmberdeepUiPicture","EmberdeepEnvironmentFx","EmberdeepSubtitleBand","EmberdeepOutcomeVeil"})
                StringAssert.DoesNotContain("_EmberdeepDayGrade",ShaderText(name),name+" stays ungraded");
            // V2 surface: on the lit colour, before the firelight and the forecast ember.
            var v2=ShaderText("EmberdeepV2Surface");
            Assert.Less(v2.IndexOf("color.rgb=lerp(color.rgb,color.rgb*_EmberdeepDayGrade"),v2.IndexOf("// Firelight from below"),"the fire's glow stays ungraded");
            var hex=ShaderText("EmberdeepHexTiles");
            if(hex.Contains("_EmberdeepDayGrade"))StringAssert.Contains(line,hex.Replace(" ",""),"hex tiles: the same line");
        }
        static string ShaderText(string name)
        {
            var path=Path.Combine(Application.dataPath,"FireRescue/Resources/"+name+".shader");
            Assert.IsTrue(File.Exists(path),path);return File.ReadAllText(path);
        }

        // The driver in edit mode (no frame loop): stage looks, the night fade, the record for the camp.
        [Test] public void TheDriverAppliesAStageAndTheNightFadesTheGradeOut()
        {
            var root=new GameObject("Daylight test");int played=EmberdeepTimeOfDay.LastPlayedStage;
            try
            {
                var lamp=new GameObject("Sun").AddComponent<Light>();lamp.type=LightType.Directional;lamp.transform.SetParent(root.transform,false);
                var driver=root.AddComponent<EmberdeepDaylight>();
                int stage=3;driver.Bind(lamp,false,()=>stage,null,true);
                Assert.AreEqual(3,driver.Stage);Assert.AreEqual(3,EmberdeepTimeOfDay.LastPlayedStage,"the fireground records its level for the camp");
                var look=EmberdeepTimeOfDay.ForStage(3);
                Assert.AreEqual(look.Intensity,lamp.intensity,1e-4f);Assert.AreEqual((Vector4)look.Grade,EmberdeepTimeOfDay.GlobalGrade);
                Assert.Less(Vector3.Angle(lamp.transform.forward,-EmberdeepTimeOfDay.SunDirection(look.Elevation,look.Azimuth)),.5f,"the lamp shines from the sun");
                driver.Show(9,false);Assert.IsTrue(driver.Easing,"a new level eases");
                driver.Show(9,true);Assert.IsFalse(driver.Easing);Assert.AreEqual((Vector4)EmberdeepTimeOfDay.ForStage(9).Grade,EmberdeepTimeOfDay.GlobalGrade);
                driver.Night=.5f;driver.Apply();Assert.AreEqual(.5f,EmberdeepTimeOfDay.GlobalGrade.w,1e-4f,"half night: half the grade");
                driver.Night=1;driver.Apply();
                Assert.AreEqual(0,EmberdeepTimeOfDay.GlobalGrade.w,1e-5f,"full night: the night grade alone");
                Assert.AreEqual(EmberdeepTimeOfDay.EveningIntensity,lamp.intensity,1e-4f);Assert.AreEqual(EmberdeepTimeOfDay.EveningSun,lamp.color,"full night keeps the approved night lamp");
                driver.Night=0;driver.Apply();Assert.AreEqual(1,EmberdeepTimeOfDay.GlobalGrade.w,1e-5f);
            }
            finally{Object.DestroyImmediate(root);EmberdeepTimeOfDay.ClearGlobals();EmberdeepTimeOfDay.LastPlayedStage=played;}
        }
    }
}
