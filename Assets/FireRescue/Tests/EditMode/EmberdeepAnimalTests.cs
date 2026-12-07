using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    public sealed class EmberdeepAnimalTests
    {
        static void Clear(FireRun run){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);}
        static void Tick(FireRun run,float seconds){for(int i=0;i<Mathf.CeilToInt(seconds/.05f);i++)run.Tick(.05f,false);}
        [Test] public void EmberdeepFlocksWaitClearOfTheTreesUntilTheLastSheepIsDoused()
        {
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var run=EmberdeepLevelBot.Load(stage);
                EmberdeepLevelBot.StartFight(run);
                var sheep=run.Animals[0];
                sheep.OnFire=true;
                foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.01f);
                for(int frame=0;frame<100;frame++)
                {
                    run.Tick(.05f,false);
                    Assert.AreEqual(FirePhase.Fighting,run.Phase);
                    foreach(var a in run.Animals)
                    {
                        Assert.AreEqual(AnimalState.Waiting,a.State);
                        // Clear of every trunk. Since cs:457 (play tiles on any tile) a tree may stand beside or behind the
                        // flock, so the clearance is the real distance, not depth behind every tree on the board.
                        foreach(var tree in run.Trees)
                            Assert.GreaterOrEqual(Vector2.Distance(new Vector2(a.Position.x,a.Position.z),new Vector2(tree.Position.x,tree.Position.z)),FireRun.SheepTreeClearance-.001f);
                    }
                }
                run.ApplyAnimalWater(sheep.Position+Vector3.up*FireRun.AnimalHeight,100,.1f);
                Tick(run,35);
                Assert.AreEqual(run.Animals.Length,run.AnimalsSaved,"stage "+stage);
            }
        }
        [TestCase(0)]
        [TestCase(1)]
        public void PinchLiftsABurningSheepAndReleasesItClearOfTheTree(int side)
        {
            var run=EmberdeepLevelBot.Load(2);
            EmberdeepLevelBot.StartFight(run);
            var arena=new GameObject("Sheep pinch");
            try
            {
                arena.transform.localScale=Vector3.one*.08f;
                var sheep=run.Animals[0];
                sheep.OnFire=true;
                // The game turns the pinch off while the fire burns (SheepPinchPhase); this checks the lift and release itself.
                var input=new EmberdeepSheepInteraction{PinchAllowed=true};
                void Sample(Vector3 point,float span)
                {
                    var hand=new EmberdeepPieceGrasp.Hand{PinchValid=true,PinchPointValid=true,Pinch=span,PinchPoint=point};
                    input.Step(run,arena.transform,default,default,.05f,leftPinch:side==0?hand:default,rightPinch:side==1?hand:default);
                }
                var wool=arena.transform.TransformPoint(EmberdeepSheepInteraction.Center(sheep));
                Sample(wool,.015f);
                Assert.False(input.OwnsHand(side),"tracking may start closed");
                Sample(wool,.04f);
                Sample(wool,.015f);
                Assert.AreEqual(side,sheep.HeldBy);
                var overTree=arena.transform.TransformPoint(run.Trees[0].Position+Vector3.up*1.5f);
                for(int i=0;i<8;i++)Sample(overTree,.024f);
                Assert.Greater(sheep.Position.y,1);
                Assert.True(sheep.OnFire);
                input.Step(run,arena.transform,default,default,.05f);
                Assert.True(input.OwnsHand(side),"one frame of tracking loss");
                Sample(overTree,.04f);
                Tick(run,2);
                Assert.AreEqual(-1,sheep.HeldBy);
                Assert.AreEqual(run.SheepGround(sheep.Position.x,sheep.Position.z),sheep.Position.y,1e-4f,"on its tile's ground (heights, 2026-12-05)");
                foreach(var tree in run.Trees)Assert.GreaterOrEqual(sheep.Position.z-tree.Position.z,FireRun.SheepTreeClearance-.001f);
                run.ApplyAnimalWater(sheep.Position+Vector3.up*FireRun.AnimalHeight,20,.1f);
                Assert.False(sheep.OnFire);
            }
            finally{Object.DestroyImmediate(arena);}
        }
        [TestCase(0)]
        [TestCase(1)]
        public void APinchPicksNoSheepWhileTheFireBurns(int side)
        {
            Assert.True(FireRescueGame.SheepPinchPhase(FirePhase.Preparing),"Plan");
            Assert.False(FireRescueGame.SheepPinchPhase(FirePhase.Fighting),"the fire");
            Assert.True(FireRescueGame.SheepPinchPhase(FirePhase.Cleared));Assert.True(FireRescueGame.SheepPinchPhase(FirePhase.Won));
            var run=EmberdeepLevelBot.Load(2);
            EmberdeepLevelBot.StartFight(run);
            var arena=new GameObject("Sheep pinch in the fire");
            try
            {
                arena.transform.localScale=Vector3.one*.08f;
                var sheep=run.Animals[0];
                var input=new EmberdeepSheepInteraction{PinchAllowed=FireRescueGame.SheepPinchPhase(run.Phase)};
                var wool=arena.transform.TransformPoint(EmberdeepSheepInteraction.Center(sheep));
                foreach(float span in new[]{.04f,.015f,.04f,.015f})
                {
                    var hand=new EmberdeepPieceGrasp.Hand{PinchValid=true,PinchPointValid=true,Pinch=span,PinchPoint=wool};
                    input.Step(run,arena.transform,default,default,.05f,leftPinch:side==0?hand:default,rightPinch:side==1?hand:default);
                }
                Assert.False(input.OwnsHand(side),"no pinch pick-up during the fire");
                Assert.AreEqual(-1,sheep.HeldBy);
                input.PinchAllowed=true;
                foreach(float span in new[]{.04f,.015f})
                {
                    var hand=new EmberdeepPieceGrasp.Hand{PinchValid=true,PinchPointValid=true,Pinch=span,PinchPoint=wool};
                    input.Step(run,arena.transform,default,default,.05f,leftPinch:side==0?hand:default,rightPinch:side==1?hand:default);
                }
                Assert.AreEqual(side,sheep.HeldBy,"the same pinch picks it up once allowed");
            }
            finally{Object.DestroyImmediate(arena);}
        }
        [Test] public void EverySectorHasAnAuthoredFlockAndNoTreeCash()
        {
            var run=new FireRun();int[] counts={3,4,5,6,8};
            for(int stage=0;stage<5;stage++)
            {
                Assert.True(run.StartStage());Assert.AreEqual(counts[stage],run.Animals.Length);
                int before=run.Coins;run.ApplyWater(run.Trees[0].Position,1000,.1f);
                Assert.AreEqual(before,run.Coins,"Extinguishing a tree earns score, not cash");
                Clear(run);Tick(run,14);Assert.AreEqual(counts[stage],run.AnimalsSaved,"Allow the final queued sheep to finish celebrating");
            }
        }
        [Test] public void ClearCorridorRescuesBeforeTheWholeIncidentIsOut()
        {
            var run=new FireRun();run.StartStage();run.ApplyWater(run.Trees[0].Position,1000,.1f);run.ApplyWater(run.Trees[1].Position,1000,.1f);
            Tick(run,4);Assert.AreEqual(FirePhase.Fighting,run.Phase);Assert.Greater(run.AnimalsSaved,0);Assert.Greater(run.Coins,0);
        }
        [Test] public void BlockedFlockWandersWithinItsSafeHomeArea()
        {
            var run=new FireRun();run.StartStage();var home=run.Animals[1].Home;Tick(run,3);
            Assert.AreEqual(AnimalState.Waiting,run.Animals[1].State);Assert.Greater(Vector3.Distance(home,run.Animals[1].Position),.01f);Assert.Less(Vector3.Distance(home,run.Animals[1].Position),.5f);Assert.Zero(run.Coins);
        }
        [Test] public void WaterProtectsWithoutRewardingRepeatedHits()
        {
            var run=new FireRun();run.StartStage();Tick(run,12);var a=run.Animals[1];Assert.Less(a.Health,1);
            run.ApplyAnimalWater(a.Position+Vector3.up*.45f,50,.6f);float health=a.Health;
            Tick(run,4);Assert.AreEqual(health,a.Health,.0001f);Assert.Greater(a.Wetness,0);Assert.Zero(run.Coins);
        }
        [Test] public void FarFireDoesNotDamageAnimalsAndPauseDoesNotAdvanceThem()
        {
            var run=new FireRun();run.StartStage();foreach(var t in run.Trees)t.Position+=Vector3.right*100;
            var a=run.Animals[0];run.Tick(0,false);run.Tick(float.NaN,false);Assert.Zero(a.AnimationTime);
            Tick(run,12);Assert.AreEqual(1,a.Health);Assert.AreEqual(3,run.AnimalsSaved);
        }
        [Test] public void LostSheepReduceOnlyPotentialRewardAndCannotBeRevivedForCash()
        {
            var run=new FireRun();run.StartStage();run.Animals[0].Health=.001f;Tick(run,8.2f);
            Assert.AreEqual(AnimalState.Lost,run.Animals[0].State);Clear(run);Tick(run,10);
            Assert.AreEqual(2,run.AnimalsSaved);Assert.AreEqual(25+2*25,run.Coins);
            run.ApplyAnimalWater(run.Animals[0].Position,10000,100);run.EvacuateSafeAnimals();Assert.AreEqual(75,run.Coins);
        }
        [Test] public void ArrivalPaysOnceAndSafeDepartureSettlesUnfinishedAnimations()
        {
            // Intent changed (owner 2026-11-28): every survivor is paid the moment the forest is saved (the count and the
            // coins were short while the last sheep walked to the creek); arrival pops the reward without paying again.
            var run=new FireRun();run.StartStage();Clear(run);Assert.AreEqual(100,run.Coins);
            run.EvacuateSafeAnimals();Assert.AreEqual(100,run.Coins);Tick(run,20);run.EvacuateSafeAnimals();Assert.AreEqual(100,run.Coins);
            Assert.True(run.StartStage());Assert.AreEqual(100,run.Coins);Assert.Zero(run.AnimalsSaved);
        }
        [Test] public void RetryRewindsAnimalPayoutAndHealthTogether()
        {
            var run=new FireRun();run.StartStage();run.ApplyWater(run.Trees[0].Position,1000,.1f);run.ApplyWater(run.Trees[1].Position,1000,.1f);Tick(run,4);
            Assert.Greater(run.Coins,0);Assert.True(run.RetryStage());Assert.Zero(run.Coins);Assert.Zero(run.AnimalsSaved);
            foreach(var a in run.Animals){Assert.AreEqual(1,a.Health);Assert.AreEqual(AnimalState.Waiting,a.State);}
        }
        [Test] public void InvalidWaterAndBackgroundTimeCannotCreateProtectionOrCash()
        {
            var run=new FireRun();run.StartStage();var a=run.Animals[0];
            run.ApplyAnimalWater(a.Position,float.NaN,1);run.ApplyAnimalWater(a.Position,-1,1);run.ApplyAnimalWater(new Vector3(float.NaN,0,0),100,1);
            Assert.Zero(a.Wetness);run.Tick(100,false);Assert.That(a.AnimationTime,Is.LessThanOrEqualTo(.10001f));Assert.Zero(run.Coins);
        }
        [Test] public void FireCausesVisiblePanicUntilWaterExtinguishesAndProtects()
        {
            var run=new FireRun();run.StartStage();Tick(run,9);var a=run.Animals[1];
            Assert.True(a.OnFire);Assert.Greater(a.Velocity.magnitude,.4f);Assert.Greater(run.AnimalsOnFire,0);
            var before=a.Health;Tick(run,1);Assert.Less(a.Health,before);
            run.ApplyAnimalWater(a.Position+Vector3.up*FireRun.AnimalHeight,30,.1f);Assert.False(a.OnFire);
            Tick(run,3);Assert.False(a.OnFire);Assert.Greater(a.Wetness,0);
        }
        [Test] public void LastBurningAnimalKeepsWaterAvailableAfterTreesAreExtinguished()
        {
            var run=new FireRun();run.StartStage();Tick(run,9);
            foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);
            Assert.Zero(run.Burning);Assert.Greater(run.AnimalsOnFire,0);Assert.AreEqual(FirePhase.Fighting,run.Phase);
            foreach(var a in run.Animals)run.ApplyWater(a.Position+Vector3.up*FireRun.AnimalHeight,100,.25f);
            run.Tick(.05f,false);Assert.AreEqual(FirePhase.Cleared,run.Phase);
        }
        [Test] public void SheepSharingAnEscapeLaneQueueInsteadOfRunningThroughEachOther()
        {
            var run=new FireRun();run.StartStage();Clear(run);
            for(int frame=0;frame<200;frame++)
            {
                run.Tick(.05f,false);var a=run.Animals[0];var b=run.Animals[2];
                if(a.State!=AnimalState.Rescued && b.State!=AnimalState.Rescued)
                    Assert.Greater(Vector3.Distance(a.Position,b.Position),1,"Followers wait for the arrival celebration to finish");
            }
            Assert.AreEqual(3,run.AnimalsSaved);
        }
    }
}
