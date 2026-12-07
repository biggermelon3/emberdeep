using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // The owner's 2026-11-28 list: calm levels have no weathervane; sheep spots on the bank never overlap; the sheep count,
    // their coins and the gem are final at the clear; the gem starts at 60; a flat hand slapped down pumps; a palm splash
    // counts anywhere up the tree.
    public sealed class EmberdeepOwnerListTests
    {
        [Test] public void OnlyLevelsWithWindHaveAWeathervane()
        {
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var run=EmberdeepLevelBot.Load(stage);var wind=EmberdeepLevels.For(stage).Wind;string at="stage "+stage;
                Assert.AreEqual(wind.Strength>0 || (wind.Shifts && wind.ShiftStrength>0),run.WindyLevel,at);
                // The vane arrives with WINDY RIDGE. 10 levels (LEVELS 2026-12-03): later levels may be calm again (STONE FORD
                // and GREAT PASTURE teach the board and the fan in a calm), never one before it.
                if(stage<EmberdeepPlanSpirit.WindStage)Assert.False(run.WindyLevel,at+": calm before WINDY RIDGE");
                if(stage==EmberdeepPlanSpirit.WindStage)Assert.True(run.WindyLevel,at+": WINDY RIDGE has wind");
            }
            Assert.False(new FireRun().WindyLevel,"the legacy flow has no board wind");
        }

        [Test] public void EverySheepSpotOnTheBankIsClearOfTheOthers()
        {
            float minimum=float.MaxValue;
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var run=EmberdeepLevelBot.Load(stage);var flock=run.Animals;string at="stage "+stage;
                for(int i=0;i<flock.Length;i++)
                {
                    Assert.LessOrEqual(Mathf.Abs(flock[i].Pasture.x),FireRun.PastureMaxX+1e-4f,at+" inside the bank");
                    for(int j=i+1;j<flock.Length;j++)
                    {
                        float d=Vector2.Distance(new Vector2(flock[i].Pasture.x,flock[i].Pasture.z),new Vector2(flock[j].Pasture.x,flock[j].Pasture.z));
                        minimum=Mathf.Min(minimum,d);
                        Assert.GreaterOrEqual(d,FireRun.PastureSpacing-1e-4f,$"{at}: sheep {i} and {j}");
                    }
                }
                // Lane order: a sheep further left on the field rests no further right on the bank.
                var order=flock.Select((a,i)=>(a,i)).OrderBy(p=>p.a.Home.x).ThenBy(p=>p.i).ToArray();
                for(int k=1;k<order.Length;k++)Assert.LessOrEqual(order[k-1].a.Pasture.x,order[k].a.Pasture.x+1e-4f,at+" lane order");
            }
            Assert.Greater(FireRun.PastureSpacing,2*FireRun.AnimalRadius,"spots wider than two sheep");
            Assert.GreaterOrEqual(FireRun.PastureRowSlots,EmberdeepLevels.Stages.Max(l=>l.SheepHomes.Length),"every level's flock fits one row");
            TestContext.WriteLine($"closest sheep spots: {minimum:F2}");
        }

        static FireRun Fight(int stage){var run=EmberdeepLevelBot.Load(stage);EmberdeepLevelBot.StartFight(run);Assert.AreEqual(FirePhase.Fighting,run.Phase);return run;}
        static void PutOutEveryFire(FireRun run){foreach(var t in run.Trees.Where(t=>t.State==TreeState.Burning).ToArray())run.ApplyWater(t.Position,1000,.05f);}

        [Test] public void ASavedForestCountsEverySurvivorAndPaysItOnce()
        {
            var run=Fight(EmberdeepPlanSpirit.TowerStage);
            int before=run.Coins;
            PutOutEveryFire(run);
            Assert.AreEqual(FirePhase.Cleared,run.Phase);
            int survivors=run.Animals.Count(a=>a.State!=AnimalState.Lost);
            Assert.Greater(survivors,0);
            Assert.Less(run.AnimalsSaved,survivors,"some sheep are still on their way to the creek");
            Assert.AreEqual(survivors,run.AnimalsSafe,"but every survivor counts the moment the forest is saved");
            Assert.True(run.Animals.All(a=>a.State==AnimalState.Lost || run.SheepSafe(a)));
            int expected=before+25*(run.IncidentIndex+1)+run.StageBonus+survivors*run.AnimalReward;
            Assert.AreEqual(expected,run.Coins,"their coins land with the clear");
            int rescued=0;run.AnimalRescued+=_=>rescued++;
            for(int i=0;i<400;i++)run.Tick(.1f,false);
            Assert.AreEqual(survivors,run.AnimalsSaved,"they all walk home");Assert.AreEqual(survivors,rescued,"each still pops its reward on arrival");
            Assert.AreEqual(expected,run.Coins,"without paying twice");
            run.EvacuateSafeAnimals();Assert.AreEqual(expected,run.Coins);
        }

        [Test] public void ASheepStillOnFireIsNotSafeAndALostOneNeverCounts()
        {
            var run=Fight(EmberdeepPlanSpirit.TowerStage);
            var a=run.Animals[0];
            Assert.False(run.SheepSafe(a),"waiting at home mid-fight");
            a.State=AnimalState.Lost;PutOutEveryFire(run);
            Assert.False(run.SheepSafe(a));Assert.AreEqual(run.Animals.Length-1,run.AnimalsSafe);
        }

        [Test] public void TheGemStartsAtSixtyAndASavedForestFillsIt()
        {
            Assert.AreEqual(60,EmberdeepWaterTuning.GemCapacity);
            var run=Fight(1);
            Assert.AreEqual(60,run.MagicCapacity);Assert.AreEqual(60,run.MagicWater);
            for(int i=0;i<20;i++)run.TickMagic(.1f,true,true);
            Assert.Less(run.MagicWater,run.MagicCapacity);
            PutOutEveryFire(run);
            Assert.AreEqual(FirePhase.Cleared,run.Phase);
            Assert.AreEqual(run.MagicCapacity,run.MagicWater,"full the moment the forest is saved");
            Assert.False(run.GemPassiveRefilling,"nothing left to refill, so no fill tone");
            for(int i=0;i<10;i++)run.TickMagic(.1f,false,true);Assert.AreEqual(run.MagicCapacity,run.MagicWater);
        }

        // ---- Pump slap ----
        static readonly Vector3 Top=new(.3f,.9f,.4f);
        const float Dt=1/72f;
        static EmberdeepFistHammer.Hand Palm(float height,Vector3 normal,float closure=.1f,float lateral=0)=>
            new(true,Top+Vector3.up*height+Vector3.right*lateral,closure,normal);
        static int Slap(EmberdeepFistHammer hammer,Vector3 normal,float closure=.1f,float lateral=0,float speed=1.4f)
        {
            int strikes=0;
            for(int i=0;i<4;i++)hammer.Sample(Palm(.18f,normal,closure,lateral),default,Top,Vector3.up,Dt);
            for(float h=.18f;h>-.02f;){h=Mathf.Max(-.02f,h-speed*Dt);if(hammer.Sample(Palm(h,normal,closure,lateral),default,Top,Vector3.up,Dt))strikes++;}
            return strikes;
        }
        [Test] public void AFlatHandSlappedDownOnTheCapPumps()
        {
            var hammer=new EmberdeepFistHammer();
            Assert.AreEqual(1,Slap(hammer,Vector3.down));
            Assert.AreEqual(1,Slap(new EmberdeepFistHammer(),Quaternion.Euler(50,0,0)*Vector3.down),"a palm tilted 50 deg still slaps");
            Assert.AreEqual(1,Slap(new EmberdeepFistHammer(),Vector3.down,.4f),"a relaxed, half-open hand counts");
            Assert.AreEqual(1,Slap(new EmberdeepFistHammer(),Vector3.down,.1f,EmberdeepWaterTuning.SlapRadius*.9f),"a palm reaches a little wider than a fist");
        }
        [Test] public void APalmThatIsNotFacingDownOrMovesSlowlyNeverPumps()
        {
            Assert.AreEqual(0,Slap(new EmberdeepFistHammer(),Vector3.up),"back of the hand down");
            Assert.AreEqual(0,Slap(new EmberdeepFistHammer(),Vector3.right),"edge of the hand (a chop)");
            Assert.AreEqual(0,Slap(new EmberdeepFistHammer(),Vector3.down,.1f,0,.2f),"lowered slowly onto the cap");
            Assert.AreEqual(0,Slap(new EmberdeepFistHammer(),Vector3.down,.1f,EmberdeepWaterTuning.SlapRadius+.03f),"beside the pump");
            Assert.AreEqual(0,Slap(new EmberdeepFistHammer(),Vector3.down,.5f),"half closed is neither a fist nor a flat hand");
            var frameless=new EmberdeepFistHammer.Hand(true,Top,.1f);Assert.False(frameless.HasPalm,"no palm frame: fist only (the bell)");
        }
        [Test] public void AFistStillPumpsWhateverWayItsPalmFaces()
        {
            Assert.AreEqual(1,Slap(new EmberdeepFistHammer(),Vector3.up,.95f));
        }
        [Test] public void ATrackedHandCarriesItsPalmFrame()
        {
            var tracked=new FireToolManipulation.Hand{Valid=true,Contact=Top,Closure=.1f,HasGripFrame=true,GripRotation=Quaternion.Euler(180,0,0)};
            var hand=EmberdeepFistHammer.Hand.Of(tracked,true);
            Assert.True(hand.HasPalm);Assert.AreEqual(-1,hand.PalmNormal.y,1e-4f,"grip up is out of the palm");Assert.True(hand.IsSlap(Vector3.up));
            tracked.HasGripFrame=false;Assert.False(EmberdeepFistHammer.Hand.Of(tracked,true).HasPalm);
        }

        // ---- Palm splash reach ----
        // Owner 2026-12-03: the 2026-11-28 first-hit stop (aim at a crown, the stream lands on it) is gone; the palm ray lands
        // on the board and the stream waters what it flies through (EmberdeepPalmAimTests). The splash's column rule stays.
        const float Radius=.82f;
        [Test] public void APalmSplashCountsAnywhereUpTheTreeAndBetweenTwoTreesForBoth()
        {
            var tree=new FireRun.Tree{Position=new Vector3(1,.7f,4)};
            Assert.True(FireRun.WaterReaches(tree,new Vector3(1.6f,1.85f,4),Radius,true),"high in the crown");
            Assert.False(FireRun.WaterReaches(tree,new Vector3(1,.7f+FireRun.CrownColumn+Radius+.05f,4),Radius,true),"above the tree");
            var next=new FireRun.Tree{Position=new Vector3(1+EmberdeepBoardLayout.RowSpacing,.7f,4)}; // neighbouring tiles are RowSpacing apart (hex)
            var between=new Vector3(1+EmberdeepBoardLayout.RowSpacing*.5f,.4f,4);
            Assert.True(FireRun.WaterReaches(tree,between,Radius,true) && FireRun.WaterReaches(next,between,Radius,true),"a splash between neighbours waters both");
            var onOne=new Vector3(1.25f,1.2f,4);
            Assert.False(FireRun.WaterReaches(next,onOne,Radius,true),"a hit on one tree does not reach the next");
        }
    }
}
