using System.IO;
using NUnit.Framework;

namespace FireRescue.Tests
{
    // Suite-wide defaults for the PlayMode tests (owner 2026-11-28): the Plan intro on TOWER HILL / WINDY RIDGE (spirit
    // line, grey-out, bell lock) depends on the editor's saved hint keys, which other tests reset (SHOW HINTS clears the
    // intro keys too). It is off for the whole suite; EmberdeepPlanSpiritPlayTests turns it on for its own tests.
    // The editor's own tutorial keys (2026-12-05): the camp's NEW GAME, SHOW HINTS and HOW TO PLAY reset them, and many
    // tests press those, so the suite puts them back as they were when it ends (EmberdeepTutorialPrefs).
    // The editor's own saved campaign (LEVELDATA 2026-12-05): the session run saves at every level boundary, so the suite
    // saves to a scratch file instead (EmberdeepSave.PathOverride), no camp reads a save unless a test relaunches
    // (EmberdeepSession.Relaunch), and the real file is put back as it was if anything touched it.
    // The water hand (2026-12-05): right by default now, but the suite's synthetic hands were written for a left water
    // hand, so the suite runs with a saved left hand (tests of the default delete the key) and puts the key back after.
    [SetUpFixture]
    public sealed class EmberdeepPlayTestDefaults
    {
        public const bool PlanIntro=false;
        public static readonly string ScratchSave=Path.Combine(Path.GetTempPath(),"emberdeep-playtests-campaign.json");
        EmberdeepTutorialPrefs.Snapshot tutorialKeys;
        string realSave;byte[] realBytes;int? waterHand;
        [OneTimeSetUp] public void Off()
        {
            waterHand=UnityEngine.PlayerPrefs.HasKey(EmberdeepWaterHand.PrefsKey)?UnityEngine.PlayerPrefs.GetInt(EmberdeepWaterHand.PrefsKey):null;
            UnityEngine.PlayerPrefs.SetInt(EmberdeepWaterHand.PrefsKey,EmberdeepWaterHand.LeftValue);EmberdeepWaterHand.Reload();
            EmberdeepPlanSpirit.Enabled=PlanIntro;tutorialKeys=EmberdeepTutorialPrefs.Take();
            EmberdeepSave.PathOverride=null;realSave=EmberdeepSave.FilePath;realBytes=File.Exists(realSave)?File.ReadAllBytes(realSave):null;
            EmberdeepSave.PathOverride=ScratchSave;EmberdeepSave.Delete();EmberdeepSession.SkipSavedRestore();
        }
        [OneTimeTearDown] public void On()
        {
            EmberdeepPlanSpirit.Enabled=true;tutorialKeys?.Restore();
            if(waterHand.HasValue)UnityEngine.PlayerPrefs.SetInt(EmberdeepWaterHand.PrefsKey,waterHand.Value);else UnityEngine.PlayerPrefs.DeleteKey(EmberdeepWaterHand.PrefsKey);
            UnityEngine.PlayerPrefs.Save();EmberdeepWaterHand.Reload();
            EmberdeepSave.Delete();EmberdeepSave.PathOverride=null;
            bool now=File.Exists(realSave);
            if(realBytes!=null && (!now || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(realSave),realBytes)))File.WriteAllBytes(realSave,realBytes);
            else if(realBytes==null && now)File.Delete(realSave);
        }
    }
}
