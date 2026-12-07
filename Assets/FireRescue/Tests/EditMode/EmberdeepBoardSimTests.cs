using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // LoopSpec §4.1-4.4 (workstream L2): grass, wind, lasting wetness and the forecast, in the goddess flow.
    public sealed class EmberdeepBoardSimTests
    {
        // The field layout belongs to the generator (workstream O reshapes it), so these tests find their
        // trees by position: an interior tree with tree neighbours all round but one, and grass beside it.
        // Since the levels are hand-authored (LV), the rules run on the generated grids they were written against
        // (EmberdeepLevels.GeneratedGrid via FireRun.LevelOverride), so retuning a level never moves these tests.
        // Hex tiles (2026-12-02, flat-top): a tile's six neighbours lie straight back (0 degrees, board yaw as the wind
        // uses it), back right (60), front right (120), straight front (180), front left (240) and back left (300).
        sealed class Cross { public FireRun Run; public int Centre; public int[] Around; public int Back=>Around[0]; public int Front=>Around[3]; }
        static readonly float[] Directions={0,60,120,180,240,300};
        static Cross Field()
        {
            for(int stage=5;stage>=2;stage--) // incidents 4..1 (stage cut, T: was stages 7..4)
            {
                var run=Board(stage);if(run.Grass.Length==0)continue;
                for(int i=0;i<run.Trees.Length;i++)
                {
                    var around=new int[6];int trees=0;
                    for(int k=0;k<6;k++){var d=FireWindPlan.Direction(Directions[k]);around[k]=Toward(run,i,new Vector2(d.x,d.z),1.3f);if(around[k]>=0)trees++;}
                    bool grass=false;foreach(var g in run.Grass)grass|=Flat(g.Position,run.Trees[i].Position)<EmberdeepBoardLayout.RowSpacing+.05f;
                    // Straight back and front must be trees (the wind tests below blow along the columns).
                    if(trees>=5 && around[0]>=0 && around[3]>=0 && grass)return new Cross{Run=run,Centre=i,Around=around};
                }
            }
            Assert.Fail("no interior tree with grass beside it on any board");return null;
        }
        static float Flat(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        // The nearest tree from `from` within 25 degrees of `direction` (board x/z), between `beyond` and `within` away.
        static int Toward(FireRun run,int from,Vector2 direction,float within,float beyond=0)
        {
            int best=-1;float near=within;var p=run.Trees[from].Position;
            for(int j=0;j<run.Trees.Length;j++)
            {
                var d=new Vector2(run.Trees[j].Position.x-p.x,run.Trees[j].Position.z-p.z);float m=d.magnitude;
                if(j==from || m<=beyond || m>=near || Vector2.Angle(d,direction)>25)continue;
                near=m;best=j;
            }
            return best;
        }
        static float TreeEvery(FireRun run)=>run.CatchSeconds(FireFuel.Tree);

        static FireRun Board(int stage)
        {
            var run=new FireRun(true);typeof(FireRun).GetProperty("Stage").SetValue(run,stage);run.LevelOverride=EmberdeepLevels.GeneratedGrid(stage);
            Assert.IsTrue(run.StartStage());Assert.AreEqual(FirePhase.Fighting,run.Phase);return run;
        }
        // Only the given trees burn; grass is taken out of play unless asked for.
        static void Only(FireRun run,bool grass,params int[] burning)
        {
            foreach(var t in run.Trees){t.State=TreeState.Safe;t.Heat=0;t.Wetness=0;t.Fuel=100;}
            foreach(var g in run.Grass){g.State=grass?TreeState.Safe:TreeState.Burnt;g.Heat=0;g.Wetness=0;g.Fuel=100;}
            foreach(var b in burning){run.Trees[b].State=TreeState.Burning;run.Trees[b].Heat=100;}
            run.InvalidateForecast();
        }
        static void Run(FireRun run,float seconds){float end=run.Elapsed+seconds;for(int i=0;i<10000 && run.Elapsed<end-1e-4f && run.Phase==FirePhase.Fighting;i++)run.Tick(.05f,false);}
        static TreeState[] States(FireRun run){var s=new TreeState[run.CellCount];for(int c=0;c<s.Length;c++)s[c]=run.Cell(c).State;return s;}
        // Ticks until the next catch (or the time runs out) and returns the cell that caught.
        static int NextCatch(FireRun run,float seconds,float dt=.05f)
        {
            for(float t=0;t<seconds && run.Phase==FirePhase.Fighting;t+=dt)
            {
                var before=States(run);run.Tick(dt,false);
                for(int c=0;c<before.Length;c++)if(before[c]==TreeState.Safe && run.Cell(c).State==TreeState.Burning)return c;
            }
            return -1;
        }
        // Every catch over an idle stretch, in order, with the forecast read just before each frame.
        static List<int> Play(FireRun run,float seconds,float dt,List<int> forecasts=null)
        {
            var caught=new List<int>();
            for(float t=0;t<seconds && run.Phase==FirePhase.Fighting;t+=dt)
            {
                int expected=run.ForecastCell(0);var before=States(run);run.Tick(dt,false);
                for(int c=0;c<before.Length;c++)if(before[c]==TreeState.Safe && run.Cell(c).State==TreeState.Burning){caught.Add(c);forecasts?.Add(expected);}
            }
            return caught;
        }

        // Full wind toward each neighbour in turn: that neighbour catches first. Toward the one missing tree neighbour
        // (grass, out of play here) nothing is aligned, so that case is skipped.
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void DownwindNeighbourCatchesFirst(int direction)
        {
            var x=Field();var run=x.Run;int expected=x.Around[direction];
            if(expected<0)return;
            run.WindOverride=new FireWindPlan(Directions[direction],1);Only(run,false,x.Centre);
            Assert.AreEqual(expected,run.ForecastCell(0),"forecast");
            Assert.AreEqual(expected,NextCatch(run,TreeEvery(run)+1),"actual");
        }
        [Test] public void WindAcrossTwoNeighboursTakesTheFrontOneThenTheOther()
        {
            // Wind 90 (to the right) is 30 degrees off both right-hand neighbours: a tie, which goes to the lower cell (the
            // front line comes first). Then the back one.
            var x=Field();var run=x.Run;int fr=x.Around[2],br=x.Around[1];
            if(fr<0 || br<0)return;
            run.WindOverride=new FireWindPlan(90,1);Only(run,false,x.Centre);
            foreach(var t in run.Trees)if(t!=run.Trees[x.Centre] && t!=run.Trees[fr] && t!=run.Trees[br])t.State=TreeState.Saved;
            run.InvalidateForecast();
            Assert.Less(fr,br);Assert.AreEqual(fr,NextCatch(run,TreeEvery(run)+1));Assert.AreEqual(br,NextCatch(run,TreeEvery(run)+1));
        }
        [Test] public void FireOnlySpreadsToANeighbouringTileEvenInFullWind()
        {
            // Neighbours are 1.15 apart, the next ring sqrt(3) x 1.15 = 1.99 and 2.3. Reach stops short of it in any wind,
            // and still reaches a neighbour straight upwind.
            Assert.Less(EmberdeepBoardTuning.MaxReach,Mathf.Sqrt(3)*EmberdeepBoardLayout.RowSpacing);
            Assert.Greater(EmberdeepBoardTuning.BaseReach,EmberdeepBoardLayout.RowSpacing);
            Assert.Greater(EmberdeepBoardTuning.BaseReach-EmberdeepBoardTuning.WindReach,EmberdeepBoardLayout.RowSpacing,"upwind still reaches a neighbour");
            var x=Field();int stage=x.Run.Stage;var p=x.Run.Trees[x.Centre].Position;
            // Every neighbour out of play (Saved never catches): only the second ring can burn. Blow straight at each of its
            // directions in turn.
            foreach(float degrees in new[]{0f,30f,60f,90f,120f,150f,180f,210f,240f,270f,300f,330f})
            {
                var run=Board(stage);run.WindOverride=new FireWindPlan(degrees,1);Only(run,false,x.Centre);
                foreach(var t in run.Trees)if(Flat(t.Position,p)>.1f && Flat(t.Position,p)<1.3f)t.State=TreeState.Saved;
                run.InvalidateForecast();
                Assert.AreEqual(-1,run.ForecastCell(0),"wind "+degrees);Assert.AreEqual(-1,NextCatch(run,TreeEvery(run)+1),"wind "+degrees+": no tile jumped");
            }
            // Straight upwind, with only that neighbour dry: it still catches.
            var up=Board(stage);int front=x.Front;up.WindOverride=new FireWindPlan(0,1);Only(up,false,x.Centre);
            foreach(var t in up.Trees)if(t!=up.Trees[x.Centre] && t!=up.Trees[front])t.State=TreeState.Saved;
            up.InvalidateForecast();Assert.AreEqual(front,NextCatch(up,TreeEvery(up)+1),"upwind neighbour");
        }
        [Test] public void SpreadIsDeterministicAcrossRunsAndFrameRates()
        {
            // Incident 3: 30 trees, 10 grass patches, wind to the left that shifts toward the player at 26.25 s.
            var a=Board(4);var b=Board(4);var c=Board(4); // FOREST FRONT (stage 4 since the stage cut)
            Assert.Greater(a.Grass.Length,0);Assert.IsTrue(a.WindPlan.Shifts);
            var first=Play(a,60,.05f);var second=Play(b,60,.05f);var coarse=Play(c,60,.1f);
            Assert.Greater(first.Count,4,"fire spread through trees and grass");
            CollectionAssert.AreEqual(first,second,"same inputs, same catches");
            CollectionAssert.AreEqual(first,coarse,"10 Hz and 20 Hz frames give the same catch order");
        }
        [Test] public void ForecastIsTheActualNextCatch()
        {
            var run=Board(4);var forecasts=new List<int>();var caught=Play(run,70,.05f,forecasts);
            Assert.Greater(caught.Count,4);
            CollectionAssert.AreEqual(caught,forecasts,"every catch was the forecast's first slot the frame before");
            // The second slot is the catch after the next one, when nobody intervenes.
            var again=Board(4);int second=again.ForecastCell(1);Assert.GreaterOrEqual(second,0);
            Assert.AreEqual(again.ForecastCell(0),NextCatch(again,20));Assert.AreEqual(second,NextCatch(again,20));
        }
        [Test] public void PlanPhaseForecastIsWhatCatchesAfterStart()
        {
            var run=new FireRun(true);typeof(FireRun).GetProperty("Stage").SetValue(run,4);run.LevelOverride=EmberdeepLevels.GeneratedGrid(4); // was stage 6 before the stage cut
            Assert.IsTrue(run.StartStage(true));Assert.AreEqual(FirePhase.Preparing,run.Phase);
            int next=run.ForecastCell(0),after=run.ForecastCell(1);
            Assert.GreaterOrEqual(next,0);Assert.GreaterOrEqual(after,0);Assert.Greater(run.ForecastSeconds(0),0);
            for(int i=0;i<200;i++)run.TickPreparation(.1f);Assert.AreEqual(FirePhase.Preparing,run.Phase,"time is stopped in Plan");
            Assert.AreEqual(next,run.ForecastCell(0));
            run.BeginCountdown();for(int i=0;i<31 && run.Phase==FirePhase.Preparing;i++)run.TickPreparation(.1f);
            Assert.AreEqual(FirePhase.Fighting,run.Phase);
            Assert.AreEqual(next,NextCatch(run,20));Assert.AreEqual(after,NextCatch(run,20));
        }
        [Test] public void SoakingTheForecastTreeMovesTheForecastHonestly()
        {
            var x=Field();var run=x.Run;int Right=x.Back;run.WindOverride=new FireWindPlan(0,1);Only(run,false,x.Centre);
            Assert.AreEqual(Right,run.ForecastCell(0));
            Run(run,TreeEvery(run)-4);Assert.AreEqual(Right,run.ForecastCell(0));
            // Soaked 4 s before the catch it is still wet then; soaked 9+ s before it would be dry again.
            run.ApplyWater(run.Trees[Right].Position,1,.1f,EmberdeepBoardTuning.FullSoak);
            int next=run.ForecastCell(0);Assert.AreNotEqual(Right,next,"a tree still wet at the catch is not forecast");
            Assert.AreEqual(next,NextCatch(run,6));Assert.AreEqual(TreeState.Safe,run.Trees[Right].State);
        }
        [Test] public void FullSoakProtectsForAboutEightSeconds()
        {
            Assert.AreEqual(8,(EmberdeepBoardTuning.FullSoak-EmberdeepBoardTuning.WetBlock)/EmberdeepBoardTuning.Tree.WetDecay,.01f);
            var x=Field();var run=x.Run;int Right=x.Back;run.WindOverride=new FireWindPlan(0,1);Only(run,false,x.Centre);
            // Soak the downwind tree 4 s before the tree catch: it is still wet then, and is passed over.
            Run(run,TreeEvery(run)-4);
            run.ApplyWater(run.Trees[Right].Position,1,.1f,EmberdeepBoardTuning.FullSoak);float soaked=run.Elapsed;
            int first=NextCatch(run,6);Assert.GreaterOrEqual(first,0);Assert.AreNotEqual(Right,first);
            Assert.AreEqual(TreeState.Safe,run.Trees[Right].State,"wet at the catch: skipped");
            Run(run,7.9f-(run.Elapsed-soaked));
            Assert.GreaterOrEqual(run.Trees[Right].Wetness,EmberdeepBoardTuning.WetBlock,"still protected at 7.9 s");
            Assert.Greater(EmberdeepBoardTuning.WetLook(run.Trees[Right].Wetness),0,"and still looks wet");
            Run(run,8.1f-(run.Elapsed-soaked));
            Assert.Less(run.Trees[Right].Wetness,EmberdeepBoardTuning.WetBlock,"dry again after 8 s");
            Assert.Zero(EmberdeepBoardTuning.WetLook(run.Trees[Right].Wetness),"looks dry exactly when it can catch");
            foreach(var t in run.Trees)if(t!=run.Trees[x.Centre] && t!=run.Trees[Right])t.State=TreeState.Saved;
            run.InvalidateForecast();Assert.AreEqual(Right,run.ForecastCell(0),"once dry it can be forecast to catch again");
        }
        [Test] public void GrassIsShortOffTheTrunksAndCatchesBeforeTrees()
        {
            var x=Field();var run=x.Run;Assert.Greater(run.Grass.Length,0);
            foreach(var g in run.Grass)
            {
                Assert.Less(g.Position.y-run.GroundAt(g.Position.x,g.Position.z),.3f,"short over its tile (heights)");Assert.AreEqual(FireFuel.Grass,g.Kind);
                foreach(var t in run.Trees)Assert.Greater(Vector2.Distance(new Vector2(g.Position.x,g.Position.z),new Vector2(t.Position.x,t.Position.z)),.6f);
            }
            run.WindOverride=new FireWindPlan(0,0);Only(run,true,x.Centre);
            float start=run.Elapsed;int first=NextCatch(run,TreeEvery(run)+1);
            Assert.IsTrue(run.IsGrassCell(first),"grass catches first");Assert.Less(run.Elapsed-start,1.6f,"within its 1.5 s clock");
            Assert.AreEqual(EmberdeepBoardTuning.Grass.IgniteHeat,run.Cell(first).Heat,"low heat");
            Assert.Less(EmberdeepBoardTuning.Grass.IgniteHeat,EmberdeepBoardTuning.Tree.IgniteHeat);
        }
        [Test] public void GrassBurnsBrieflyAndNeverCountsAsCharredTrees()
        {
            var x=Field();var run=x.Run;run.WindOverride=new FireWindPlan(0,0);Only(run,true,x.Centre);
            int patch=NextCatch(run,TreeEvery(run)+1);Assert.IsTrue(run.IsGrassCell(patch));
            float lit=run.Elapsed;int burnt=run.Burnt;
            for(int i=0;i<400 && run.Cell(patch).State==TreeState.Burning;i++)run.Tick(.05f,false);
            Assert.AreEqual(TreeState.Burnt,run.Cell(patch).State);
            Assert.AreEqual(100/EmberdeepBoardTuning.Grass.Burn,run.Elapsed-lit,.15f,"burns about 7 s");
            Assert.AreEqual(burnt,run.Burnt,"charred grass is not a charred tree");
        }
        [Test] public void GrassIsQuickToPutOut()
        {
            var x=Field();var run=x.Run;int Centre=x.Centre;Only(run,true,Centre);
            var grass=run.Grass[0];grass.State=TreeState.Burning;grass.Heat=EmberdeepBoardTuning.Grass.IgniteHeat;
            int score=run.Score,rescued=run.Rescued;
            run.ApplyWater(grass.Position,30,.1f);run.ApplyWater(run.Trees[Centre].Position,30,.1f);
            Assert.AreEqual(TreeState.Saved,grass.State,"one splash puts grass out");
            Assert.AreEqual(TreeState.Burning,run.Trees[Centre].State);Assert.AreEqual(70,run.Trees[Centre].Heat,.001f);
            Assert.AreEqual(score+EmberdeepBoardTuning.GrassScore,run.Score);Assert.AreEqual(rescued,run.Rescued,"tree rescues only");
        }
        [Test] public void ClearingTheTreesSmothersBurningGrass()
        {
            var x=Field();var run=x.Run;int Centre=x.Centre;Only(run,true,Centre);
            var grass=run.Grass[0];grass.State=TreeState.Burning;grass.Heat=10;
            foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);
            run.ApplyWater(run.Trees[Centre].Position,1000,.1f);
            Assert.That(run.Phase,Is.EqualTo(FirePhase.Cleared).Or.EqualTo(FirePhase.Won),"contained means no burning trees");Assert.AreEqual(TreeState.Saved,grass.State);
            Assert.AreEqual(-1,run.ForecastCell(0),"no forecast after the fight");
        }
        [Test] public void WindShiftGivesThreeSecondsOfWarning()
        {
            var x=Field();var run=x.Run;run.WindOverride=new FireWindPlan(90,.8f,5.25f,270,1);Only(run,false,x.Centre);
            Assert.AreEqual(1,run.WindDirection.x,1e-4f);Assert.AreEqual(.8f,run.WindStrength,1e-5f);
            Run(run,2.1f);Assert.IsFalse(run.WindWarning);
            Run(run,.3f);Assert.IsTrue(run.WindWarning);
            Assert.AreEqual(-1,run.NextWindDirection.x,1e-4f);Assert.AreEqual(1,run.NextWindStrength,1e-5f);
            Run(run,5.2f-run.Elapsed);Assert.AreEqual(1,run.WindDirection.x,1e-4f,"old wind until the shift");
            Run(run,.1f);
            Assert.AreEqual(-1,run.WindDirection.x,1e-4f);Assert.IsFalse(run.WindWarning);Assert.IsFalse(run.WindShiftPending);
        }
        [Test] public void EveryIncidentHasAWindEntryAndPalmLessonsAreCalm()
        {
            Assert.AreEqual(EmberdeepLevels.Count-FireRun.PalmLessons,FireRun.Winds.Length); // one per incident level (10 levels since 2026-12-03)
            var lesson=new FireRun(true);Assert.IsTrue(lesson.StartStage());Assert.IsTrue(lesson.IsPalmLesson);
            Assert.Zero(lesson.WindStrength);Assert.Zero(lesson.Grass.Length);Assert.GreaterOrEqual(lesson.ForecastCell(0),0,"the one palm lesson is a live grove since the stage cut");
            foreach(var plan in FireRun.Winds)
                if(plan.Shifts)Assert.AreNotEqual(0,(plan.ShiftAt*2)%1,"shift off the whole and half-second catch times");
        }
        [Test] public void LegacyToolFlowKeepsItsOriginalRules()
        {
            var run=new FireRun();Assert.IsTrue(run.StartStage());Assert.IsFalse(run.BoardRules);
            Assert.Zero(run.Grass.Length);Assert.Zero(run.WindStrength);Assert.AreEqual(-1,run.ForecastCell(0));
            run.ApplyWater(run.Trees[0].Position+Vector3.forward*.01f,.01f,.05f,1);Assert.AreEqual(1,run.Trees[0].Wetness);
            for(int i=0;i<12;i++)run.Tick(.1f,false);
            Assert.AreEqual(1-1.2f*.7f,run.Trees[0].Wetness,.001f,"legacy drying stays .7/s");
        }
    }
}
