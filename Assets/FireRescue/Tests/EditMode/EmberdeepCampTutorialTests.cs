using NUnit.Framework;
using UnityEngine;
using Step=FireRescue.EmberdeepCampTutorialFlow.Step;

namespace FireRescue.Tests
{
    // LoopSpec §9 camp tutorial (workstream T): the step flow, the camp FireRun scene and the remembered first launch.
    public sealed class EmberdeepCampTutorialTests
    {
        static void Hold(EmberdeepCampTutorialFlow flow,float seconds,bool fire,bool pump,bool sheep,bool pet)
        {for(float t=0;t<seconds;t+=.05f)flow.Tick(.05f,fire,pump,sheep,pet);}

        [Test] public void StepsRunInOrderAndEachWaitsForItsOwnDeed()
        {
            var flow=new EmberdeepCampTutorialFlow();Assert.IsFalse(flow.Active);Assert.IsFalse(flow.Tick(.1f,true,true,true,true));
            flow.Begin();Assert.AreEqual(Step.Campfire,flow.Current);Assert.AreEqual(0,flow.Chip);
            Hold(flow,5,false,true,true,true);Assert.AreEqual(Step.Campfire,flow.Current,"Only the campfire going out moves on");
            flow.Tick(.05f,true,false,false,false);Assert.IsTrue(flow.Completing);Assert.AreEqual(Step.Campfire,flow.Current,"A done moment first");
            Hold(flow,EmberdeepCampTutorialFlow.Beat+.1f,false,false,false,false);Assert.AreEqual(Step.Pump,flow.Current,"The beat holds even if the fire relights");
            Assert.AreEqual(1,flow.Chip);
            Hold(flow,3,true,false,true,true);Assert.AreEqual(Step.Pump,flow.Current);
            Hold(flow,EmberdeepCampTutorialFlow.Beat+.2f,false,true,false,false);Assert.AreEqual(Step.Sheep,flow.Current);Assert.AreEqual(2,flow.Chip);
            Hold(flow,EmberdeepCampTutorialFlow.Beat+.2f,false,false,true,false);Assert.AreEqual(Step.Pet,flow.Current);Assert.AreEqual(2,flow.Chip,"The pet closes the sheep chip");
            Hold(flow,EmberdeepCampTutorialFlow.Beat+.2f,false,false,false,true);Assert.AreEqual(Step.Done,flow.Current);Assert.AreEqual(EmberdeepCampTutorialFlow.Chips,flow.Chip);
            Assert.IsFalse(flow.Finished);Hold(flow,EmberdeepCampTutorialFlow.DoneSeconds+.1f,false,false,false,false);Assert.IsTrue(flow.Finished);
            flow.Stop();Assert.IsFalse(flow.Active);Assert.AreEqual(Step.Off,flow.Current);
        }
        // Owner's playtest 2026-12-05: a gem run dry on the burning campfire used to leave the player stuck (no pump yet).
        static void HoldDry(EmberdeepCampTutorialFlow flow,float seconds,bool fire,bool pump,bool dry)
        {for(float t=0;t<seconds;t+=.05f)flow.Tick(.05f,fire,pump,false,false,true,true,dry);}
        [Test] public void ADryGemOnTheBurningCampfireDetoursToThePumpAndBack()
        {
            var flow=new EmberdeepCampTutorialFlow();flow.Begin();
            Assert.IsTrue(flow.Tick(.05f,false,false,false,false,true,true,true),"the step changes at once");
            Assert.AreEqual(Step.Pump,flow.Current);Assert.IsTrue(flow.Detour);Assert.AreEqual(1,flow.Detours);Assert.AreEqual(1,flow.Chip);
            Assert.IsFalse(flow.ChipDone(0),"the campfire is not done");Assert.IsFalse(flow.ChipDone(1));
            HoldDry(flow,3,false,false,true);Assert.AreEqual(Step.Pump,flow.Current,"the pump step waits for a full gem");
            flow.Tick(.05f,false,true,false,false,true,true,false);Assert.IsTrue(flow.Completing);Assert.IsTrue(flow.ChipDone(1),"done while its moment plays");
            HoldDry(flow,EmberdeepCampTutorialFlow.Beat+.1f,false,false,false);
            Assert.AreEqual(Step.Campfire,flow.Current,"back to the campfire");Assert.IsFalse(flow.Detour);Assert.AreEqual(0,flow.Chip);
            Assert.IsTrue(flow.StepDone(Step.Pump));Assert.IsTrue(flow.ChipDone(1));Assert.IsFalse(flow.ChipDone(0));
            HoldDry(flow,3,false,false,true);Assert.AreEqual(Step.Campfire,flow.Current,"dry again: the pump is known now, no second detour");
            flow.Tick(.05f,true,false,false,false,true,true,false);HoldDry(flow,EmberdeepCampTutorialFlow.Beat+.1f,false,false,false);
            Assert.AreEqual(Step.Sheep,flow.Current,"the campfire done goes on to the sheep: the pump is not taught twice");
            Assert.IsTrue(flow.ChipDone(0));Assert.IsTrue(flow.ChipDone(1));Assert.IsFalse(flow.ChipDone(2));Assert.AreEqual(1,flow.Detours);
        }
        [Test] public void NoDetourOnceTheCampfireIsOutOrWithoutADryGem()
        {
            // Out with the last drop: the campfire is done, the dry gem just leads into the pump step as usual.
            var flow=new EmberdeepCampTutorialFlow();flow.Begin();
            flow.Tick(.05f,true,false,false,false,true,true,true);Assert.IsTrue(flow.Completing);
            HoldDry(flow,EmberdeepCampTutorialFlow.Beat+.1f,true,false,true);
            Assert.AreEqual(Step.Pump,flow.Current);Assert.IsFalse(flow.Detour,"the pump step in order");Assert.AreEqual(0,flow.Detours);
            flow.Tick(.05f,true,true,false,false,true,true,true);HoldDry(flow,EmberdeepCampTutorialFlow.Beat+.1f,true,false,true);
            Assert.AreEqual(Step.Sheep,flow.Current,"after the pump in order: the sheep");
            // Not in the intro, and not without the dry fact (the old overloads).
            flow.Begin(true);flow.Tick(.05f,false,false,false,false,false,true,true);Assert.AreEqual(Step.Intro,flow.Current);
            flow.Begin();Hold(flow,2,false,false,false,false);Assert.AreEqual(Step.Campfire,flow.Current);
            flow.Stop();Assert.IsFalse(flow.Detour);Assert.IsFalse(flow.StepDone(Step.Campfire));
        }
        [Test] public void TheDetourDropsTheCampfireLinesAndKeepsWhatWasDone()
        {
            var d=new EmberdeepSpiritDirector();d.Begin();var f=new EmberdeepSpiritDirector.Facts{Step=Step.Campfire};
            Assert.AreSame(EmberdeepSpiritLines.FireAim,d.Tick(.05f,f,false));
            f.Spraying=true;d.Tick(.05f,f,true);Assert.IsFalse(d.IsQueued(EmberdeepSpiritLines.FireFirstSpray),"cut 2026-12-06");
            // Dry under the aim line: the pump step; the queued campfire lines go, the pump's come in order.
            f.Spraying=false;f.Step=Step.Pump;d.Tick(.05f,f,true);
            Assert.IsFalse(d.IsQueued(EmberdeepSpiritLines.FireFirstSpray));Assert.IsFalse(d.IsQueued(EmberdeepSpiritLines.FirePress));
            Assert.AreSame(EmberdeepSpiritLines.PumpJoke,d.Tick(.05f,f,false));Assert.AreSame(EmberdeepSpiritLines.PumpHow,d.Tick(.05f,f,false));
            f.PumpMet=true;Assert.AreSame(EmberdeepSpiritLines.PumpDone,d.Tick(.05f,f,false));
            // Back at the campfire: already sprayed there, so "press the gem" is not said; the aim line was said.
            f.PumpMet=false;f.Step=Step.Campfire;
            Assert.IsNull(d.Tick(.05f,f,false));Assert.IsTrue(d.QueueEmpty);Assert.IsFalse(d.Said(EmberdeepSpiritLines.FirePress));
        }
        [Test] public void BadFrameTimesNeitherAdvanceNorBreakTheFlow()
        {
            var flow=new EmberdeepCampTutorialFlow();flow.Begin();
            Assert.IsFalse(flow.Tick(float.NaN,true,true,true,true));Assert.IsFalse(flow.Tick(-1,true,true,true,true));Assert.IsFalse(flow.Tick(float.PositiveInfinity,true,true,true,true));
            Assert.IsFalse(flow.Completing);
            flow.Tick(30,true,false,false,false);Assert.AreEqual(Step.Campfire,flow.Current,"A hitch is clamped; the beat still plays");
        }
        [Test] public void CampSceneHoldsFiresAndCalmPettableSheep()
        {
            var fires=new[]{new Vector3(1,.7f,4),new Vector3(2,1,3)};var sheep=new[]{new Vector3(3,0,2.5f),new Vector3(.3f,0,2.5f)};
            var run=FireRun.CampScene(fires,sheep);
            Assert.AreEqual(2,run.Trees.Length);Assert.AreEqual(2,run.Animals.Length);Assert.IsFalse(run.BoardRules,"No wind for the camp VFX");
            Assert.AreEqual(fires[1],run.Trees[1].Position);Assert.AreEqual(TreeState.Safe,run.Trees[0].State);Assert.Zero(run.Burning);
            foreach(var a in run.Animals)
            {
                Assert.AreEqual(AnimalState.Rescued,a.State);Assert.IsFalse(FireRun.CanHold(a),"Camp sheep are never grabbed");
                Assert.IsTrue(FireRun.CanPet(a));Assert.GreaterOrEqual(a.StateTime,1,"No rescue coin at rest");
            }
            Assert.IsTrue(EmberdeepSheepInteraction.TryPet(run.Animals[0]));Assert.IsFalse(EmberdeepSheepInteraction.TryPet(run.Animals[0]),"cooldown");
            run.Animals[1].OnFire=true;Assert.IsFalse(EmberdeepSheepInteraction.TryPet(run.Animals[1]),"No petting a burning sheep");
        }
        [Test] public void CampFrameKeepsTheIslandInsideThePalmGestureBounds()
        {
            // EmberdeepPalmGesture rejects targets outside |x|<=5.5, 1.6<=z<=12 (arena units); the island spans x -2.6..2.5,
            // z -2.93..2.08 (measured CampGround bounds, island units).
            foreach(var corner in new[]{new Vector3(-2.6f,0,-2.93f),new Vector3(2.5f,0,2.08f),new Vector3(2.5f,0,-2.93f),new Vector3(-2.6f,0,2.08f)})
            {
                var p=EmberdeepCampPlay.ToFrame(corner,0);
                Assert.LessOrEqual(Mathf.Abs(p.x),5.5f);Assert.GreaterOrEqual(p.z,1.6f);Assert.LessOrEqual(p.z,12);
            }
        }
        [Test] public void FirstLaunchIsRememberedInPlayerPrefs()
        {
            int? saved=PlayerPrefs.HasKey(EmberdeepCamp.TutorialPrefsKey)?PlayerPrefs.GetInt(EmberdeepCamp.TutorialPrefsKey):null;
            try
            {
                EmberdeepCamp.ResetTutorialSeen();Assert.IsFalse(EmberdeepCamp.TutorialSeen);
                PlayerPrefs.SetInt(EmberdeepCamp.TutorialPrefsKey,1);Assert.IsTrue(EmberdeepCamp.TutorialSeen);
            }
            finally{if(saved.HasValue)PlayerPrefs.SetInt(EmberdeepCamp.TutorialPrefsKey,saved.Value);else PlayerPrefs.DeleteKey(EmberdeepCamp.TutorialPrefsKey);PlayerPrefs.Save();}
        }
    }
}
