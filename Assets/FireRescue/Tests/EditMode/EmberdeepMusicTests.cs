using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // EmberdeepMusic (owner 2026-12-06): the menu track at camp, the level track in the fire scene, the festival through
    // the finale, crossfades, matched gains, the MUSIC setting and the spirit's duck.
    public sealed class EmberdeepMusicTests
    {
        GameObject host;
        float savedMusic;
        [SetUp]public void SetUp(){savedMusic=EmberdeepAudioSettings.Music;EmberdeepAudioSettings.SetDuck(1);}
        [TearDown]public void TearDown()
        {
            if(host)Object.DestroyImmediate(host);
            EmberdeepAudioSettings.SetMusic(savedMusic);EmberdeepAudioSettings.SetDuck(1);
        }
        EmberdeepMusic Make(System.Func<string> want)
        {
            host=new GameObject("Music test");var music=host.AddComponent<EmberdeepMusic>();music.Want=want;return music;
        }
        static readonly string[] Tracks={EmberdeepMusic.MenuTrack,EmberdeepMusic.LevelTrack,EmberdeepMusic.FinaleTrack};

        [Test]public void AllTracksLoad()
        {
            foreach(var track in Tracks)
            {
                var clip=Resources.Load<AudioClip>(track);
                Assert.IsNotNull(clip,track);Assert.Greater(clip.length,50f,track+" is the whole loop");
            }
        }

        // Each gain brings its loop's busier passages (90th percentile short-term loudness, measured 2026-12-06) to the
        // same level.
        [Test]public void GainsBalanceTheThreeLoops()
        {
            var p90=new[]{-11.7f,-10.4f,-11.1f};
            var at=new float[3];
            for(int i=0;i<3;i++)at[i]=p90[i]+20*Mathf.Log10(EmberdeepMusic.Gain(Tracks[i]));
            Assert.AreEqual(at[0],at[1],.15f,"levels match the menu");Assert.AreEqual(at[0],at[2],.15f,"the finale matches the menu");
        }

        [Test]public void MenuFadesInToItsGainTimesTheMusicSetting()
        {
            EmberdeepAudioSettings.SetMusic(.8f);
            var music=Make(()=>EmberdeepMusic.MenuTrack);
            music.Tick(0);
            Assert.AreEqual(0,music.Fade(EmberdeepMusic.MenuTrack),1e-4f,"starts silent");
            for(int i=0;i<40;i++)music.Tick(.05f);
            Assert.AreEqual(1,music.Fade(EmberdeepMusic.MenuTrack),1e-4f,"faded in after FadeIn");
            Assert.AreEqual(EmberdeepMusic.MenuGain*.8f,music.Volume(EmberdeepMusic.MenuTrack),1e-3f);
            EmberdeepAudioSettings.SetDuck(EmberdeepForestSpirit.Duck);music.Tick(.05f);
            Assert.AreEqual(EmberdeepMusic.MenuGain*.8f*EmberdeepForestSpirit.Duck,music.Volume(EmberdeepMusic.MenuTrack),1e-3f,"ducks under the voice");
        }

        [Test]public void FinaleCrossfadesThenSilenceStops()
        {
            string want=EmberdeepMusic.MenuTrack;
            var music=Make(()=>want);
            for(int i=0;i<40;i++)music.Tick(.05f);
            want=EmberdeepMusic.FinaleTrack;music.Tick(.5f);
            Assert.Greater(music.Fade(EmberdeepMusic.MenuTrack),0,"the menu is still fading out");
            Assert.Greater(music.Fade(EmberdeepMusic.FinaleTrack),0,"while the festival fades in");
            for(int i=0;i<40;i++)music.Tick(.05f);
            Assert.AreEqual(0,music.Fade(EmberdeepMusic.MenuTrack),1e-4f,"the menu is gone");
            Assert.AreEqual(1,music.Fade(EmberdeepMusic.FinaleTrack),1e-4f);
            want=null;for(int i=0;i<40;i++)music.Tick(.05f);
            Assert.AreEqual(0,music.Fade(EmberdeepMusic.FinaleTrack),1e-4f,"null fades everything out");
            Assert.AreEqual(0,music.Volume(EmberdeepMusic.FinaleTrack),1e-4f);
        }

        [Test]public void MusicCreditNamesEveryCcByAuthor()
        {
            StringAssert.Contains("Matthew Pablo",EmberdeepCamp.MusicCredit);StringAssert.Contains("CC BY 3.0",EmberdeepCamp.MusicCredit);
            StringAssert.Contains("Kevin MacLeod",EmberdeepCamp.MusicCredit);StringAssert.Contains("CC BY 4.0",EmberdeepCamp.MusicCredit);
            StringAssert.Contains("RandomMind",EmberdeepCamp.MusicCredit);
        }
    }
}
