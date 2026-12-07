using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Lines=FireRescue.EmberdeepSpiritLines;
using Step=FireRescue.EmberdeepFinaleFlow.Step;
using Flock=FireRescue.EmberdeepFinaleFlock;

namespace FireRescue.Tests
{
    // LoopSpec §9 night finale: the end.* lines (draft timing until recorded), the finale's steps, and the gathered flock
    // (EmberdeepFinaleFlock: patches round the camp, the long wander never overlaps, never leaves the moss).
    public sealed class EmberdeepFinaleTests
    {
        static EmberdeepSpiritLine Short(string id)=>EmberdeepSpiritLine.Drafted(id,.5f,"One two three.");

        [Test] public void FinaleLinesAreTimedFromTheirTextAndHaveZhRows()
        {
            Assert.AreEqual(new[]{"end.arrive","end.praise","end.credits"},Lines.Finale.Select(l=>l.Id).ToArray(),"end.sheep and end.warn cut (owner 2026-12-06)");
            Assert.IsFalse(Lines.All.Any(l=>l.Id.StartsWith("end.")),"not in the camp tutorial's All (its tests want clips)");
            var rows=File.ReadAllLines("Assets/FireRescue/Localization/Translations.tsv").Where(l=>l.Contains('\t'))
                .Select(l=>l.Split('\t')).GroupBy(p=>p[0]).ToDictionary(g=>g.Key,g=>g.First()[1]);
            foreach(var line in Lines.Finale)
            {
                Assert.IsTrue(line.Draft,line.Id);
                Assert.AreEqual("EmberdeepVoice/"+line.Id.Replace('.','_'),line.Resource);
                float t=-1;int words=0;
                foreach(var card in line.Cards)
                {
                    Assert.Greater(card.At,t,line.Id+": cards in order");t=card.At;
                    words+=EmberdeepSpiritLine.Words(card.Text);
                    Assert.IsTrue(rows.TryGetValue(card.Text,out var zh) && zh.Length>0,line.Id+": no zh row for \""+card.Text+"\"");
                }
                Assert.Less(line.Cards[^1].At,line.SpeechEnd,line.Id+": the last card starts inside the speech");
                // Reading time: the script's 2.5 words a second, with a floor per card.
                Assert.GreaterOrEqual(line.SpeechEnd,words/EmberdeepSpiritLine.DraftWordsPerSecond,line.Id);
                Assert.Less(line.SpeechEnd,words/EmberdeepSpiritLine.DraftWordsPerSecond+line.Cards.Length*EmberdeepSpiritLine.DraftMinCard,line.Id);
                Assert.AreEqual(line.SpeechEnd+EmberdeepSpiritLines.AfterWords,line.DoneAt,1e-4f,line.Id+": said just after its last word");
                Assert.AreEqual(line.SpeechEnd+EmberdeepSpiritLine.DraftTail,line.Seconds,1e-4f);
            }
        }

        [Test] public void ARecordedClipDrivesADraftLinesTiming()
        {
            var line=Lines.EndPraise;
            var fit=line.FitTo(12);
            Assert.AreNotSame(line,fit);Assert.IsFalse(fit.Draft,"timed on the clip");
            Assert.AreEqual(line.Id,fit.Id,"same clip resource");Assert.AreEqual(line.PauseAfter,fit.PauseAfter);
            Assert.AreEqual(12,fit.Seconds,1e-4f);Assert.AreEqual(12-EmberdeepSpiritLine.DraftTail,fit.SpeechEnd,1e-4f);
            Assert.AreEqual(line.Cards.Length,fit.Cards.Length);Assert.AreEqual(0,fit.Cards[0].At);
            // The cards spread over the speech by word count: "And, um, I guess that's not bad for your first day here." is 12 of
            // 18 words (the owner's script, 2026-12-06).
            Assert.AreEqual(fit.SpeechEnd*12/18f,fit.Cards[1].At,1e-3f);
            for(int i=1;i<fit.Cards.Length;i++)Assert.Greater(fit.Cards[i].At,fit.Cards[i-1].At);
            // A short clip still leaves the cards inside it; a measured line and nonsense lengths are left alone.
            var tiny=line.FitTo(1f);Assert.GreaterOrEqual(tiny.SpeechEnd,.6f-1e-4f);Assert.Less(tiny.Cards[^1].At,tiny.SpeechEnd);
            Assert.AreSame(Lines.Intro1,Lines.Intro1.FitTo(5));
            Assert.AreSame(line,line.FitTo(0));Assert.AreSame(line,line.FitTo(float.NaN));Assert.AreSame(line,line.FitTo(float.PositiveInfinity));
        }

        [Test] public void TheFinaleFallsArrivesTalksInOrderThenRolls()
        {
            var a=Short("a");var b=Short("b");var c=Short("c");
            var flow=new EmberdeepFinaleFlow(new[]{a,b,c});
            Assert.IsFalse(flow.Active);Assert.IsNull(flow.Tick(1,false,false));
            flow.Begin();Assert.AreEqual(Step.Dusk,flow.Current);Assert.AreEqual(Step.Dusk,flow.Entered);
            Assert.IsNull(flow.Tick(EmberdeepFinaleFlow.DuskSeconds-.01f,false,false));Assert.AreEqual(Step.Dusk,flow.Current);
            Assert.IsNull(flow.Tick(0,false,false),"a held clock (camp not live) holds the dusk");Assert.AreEqual(Step.Dusk,flow.Current);
            Assert.IsNull(flow.Tick(.02f,false,false));Assert.AreEqual(Step.Arrive,flow.Entered,"the spirit appears");
            Assert.IsNull(flow.Tick(.1f,false,false));Assert.AreEqual(Step.Off,flow.Entered,"Entered lasts one tick");
            Assert.IsNull(flow.Tick(EmberdeepFinaleFlow.ArriveSeconds,false,false));Assert.AreEqual(Step.Talk,flow.Current);
            Assert.IsFalse(flow.SkipShown);Assert.IsFalse(flow.Gathered);Assert.IsFalse(flow.Skip());
            Assert.AreSame(a,flow.Tick(.02f,false,false));
            Assert.IsNull(flow.Tick(.02f,true,true),"one line at a time");Assert.IsFalse(flow.SkipShown,"not during the first line");
            Assert.IsNull(flow.Tick(.02f,false,true),"waits out the pause");Assert.IsTrue(flow.SkipShown,"SKIP once the first line is said");
            Assert.IsFalse(flow.Gathered);
            Assert.AreSame(b,flow.Tick(.02f,false,false));Assert.IsTrue(flow.Gathered,"the flock gathers as end.sheep starts");
            Assert.AreSame(c,flow.Tick(.02f,false,false));
            Assert.IsNull(flow.Tick(EmberdeepFinaleFlow.RollDelay*.5f,false,false));Assert.AreEqual(Step.Talk,flow.Current);
            Assert.IsNull(flow.Tick(EmberdeepFinaleFlow.RollDelay,false,false));Assert.AreEqual(Step.Roll,flow.Entered,"the credits roll");
            Assert.IsTrue(flow.Rolling);Assert.AreEqual(3,flow.LinesStarted);Assert.IsFalse(flow.Skipped);
        }

        [Test] public void SkipAfterTheFirstLineRollsAndGathersTheFlock()
        {
            var flow=new EmberdeepFinaleFlow();flow.Begin();
            flow.Tick(EmberdeepFinaleFlow.DuskSeconds,false,false);flow.Tick(EmberdeepFinaleFlow.ArriveSeconds,false,false);
            Assert.AreSame(Lines.EndArrive,flow.Tick(.02f,false,false));
            flow.Tick(.02f,true,true);Assert.IsFalse(flow.Skip());
            flow.Tick(.02f,false,true);
            Assert.IsTrue(flow.Skip());Assert.AreEqual(Step.Roll,flow.Entered);Assert.IsTrue(flow.Skipped);Assert.IsTrue(flow.Gathered);
            Assert.IsFalse(flow.Skip(),"once");
            flow.Stop();Assert.IsFalse(flow.Active);Assert.IsNull(flow.Tick(1,false,false));
        }

        [Test] public void TheFlockIsTheRunsSavedSheepCappedToTheIsland()
        {
            Assert.AreEqual(EmberdeepFinaleFlow.MinFlock,EmberdeepFinaleFlow.FlockSize(0),"at least a few");
            Assert.AreEqual(5,EmberdeepFinaleFlow.FlockSize(5));
            Assert.AreEqual(EmberdeepFinaleFlock.Patches.Length,EmberdeepFinaleFlow.FlockSize(60));
            Assert.AreEqual(8,EmberdeepFinaleFlow.MaxFlock,"eight patches round the camp");
        }

        // ---- The wandering flock (owner item 5, 2026-12-05) -------------------------------------------------------------
        static readonly Flock.Patch[] Patches=Flock.Patches;
        // Every patch start is a clear pose, inside its patch, a body's gap from every other start (with the dance sway
        // each has room for); the first two stand on the front strip, in a seated arm's reach; the rest spread round the
        // camp, none in the tent, the fire, the logs, the sapling or the stones.
        [Test] public void ThePatchesSpreadTheFlockOverTheCampsOpenGround()
        {
            var flock=new Flock(Patches.Length);
            for(int i=0;i<Patches.Length;i++)
            {
                var p=Patches[i];
                Assert.IsTrue(Flock.Clear(p.Start,p.Yaw),p.Where+": start clear of every prop, on the moss");
                Assert.IsTrue(flock.InPatch(i,p.Start),p.Where);
                Assert.IsTrue(Flock.OnGround(p.A) && Flock.OnGround(p.B),p.Where+": the patch is on the moss");
                foreach(var prop in Flock.Props)Assert.Greater(Flock.SegmentToConvex(p.A,p.B,prop.Outline),p.Radius,p.Where+" off "+prop.Name);
                for(int j=0;j<i;j++)
                {
                    var q=Patches[j];
                    Assert.GreaterOrEqual(Flock.BodyGap(p.Start,p.Yaw,q.Start,q.Yaw),Flock.Gap,p.Where+" / "+q.Where);
                    foreach(float s in new[]{-flock.Sway[i],flock.Sway[i]})foreach(float t in new[]{-flock.Sway[j],flock.Sway[j]})
                        Assert.GreaterOrEqual(Flock.BodyGap(p.Start,p.Yaw+s,q.Start,q.Yaw+t),Flock.Gap,p.Where+" / "+q.Where+" dancing");
                }
                foreach(float s in new[]{-flock.Sway[i],flock.Sway[i]})Assert.IsTrue(Flock.Clear(p.Start,p.Yaw+s),p.Where+": room to sway");
            }
            // The front strip: in front of the front log, on the island's front edge (~.55 m ahead of a seated player).
            for(int i=0;i<2;i++)Assert.Less(Patches[i].Start.y,-2.5f,Patches[i].Where);
            // The rest: round the clearing behind the fire, out to both sides.
            float left=float.MaxValue,right=float.MinValue,back=float.MinValue;
            for(int i=2;i<Patches.Length;i++){left=Mathf.Min(left,Patches[i].Start.x);right=Mathf.Max(right,Patches[i].Start.x);back=Mathf.Max(back,Patches[i].Start.y);}
            Assert.Less(left,-.8f);Assert.Greater(right,.8f);Assert.Greater(back,0);
            // A small flock (3) is the two at the front and one just behind the fire.
            Assert.Less(Vector2.Distance(Patches[2].Start,new Vector2(EmberdeepCampPlay.CampfireAt.x,EmberdeepCampPlay.CampfireAt.z)),1);
        }

        // The geometry the wander leans on: a pose inside the tent, the fire or a log is not clear, nor one off the edge.
        [Test] public void ClearRejectsPropsAndTheEdge()
        {
            Assert.IsFalse(Flock.Clear(new Vector2(-1f,-1.4f),0),"in the tent");
            Assert.IsFalse(Flock.Clear(new Vector2(.55f,-1.55f),0),"in the campfire");
            Assert.IsFalse(Flock.Clear(new Vector2(.1f,-2.22f),90),"on the front log");
            Assert.IsFalse(Flock.Clear(new Vector2(-.42f,-2.6f),0),"facing the player on the strip, its rump in the log");
            Assert.IsFalse(Flock.Clear(new Vector2(0,-2.9f),90),"off the front edge");
            Assert.IsFalse(Flock.Clear(new Vector2(1.15f,-2.35f),0),"under the sapling");
            Assert.IsFalse(Flock.Clear(new Vector2(-.52f,.02f),0),"on a stump");
            Assert.IsTrue(Flock.Clear(new Vector2(.2f,-.75f),0),"behind the fire, any way round");
            Assert.IsTrue(Flock.Clear(new Vector2(.2f,-.75f),180));
            Assert.AreEqual(0,Flock.BodyGap(Vector2.zero,0,Vector2.zero,90)+2*Flock.HalfWidth,1e-5f,"crossed bodies touch");
            Assert.AreEqual(1-2*Flock.HalfWidth,Flock.BodyGap(Vector2.zero,90,new Vector2(0,1),90),1e-5f,"side by side, a unit apart");
        }

        // Six minutes of wandering at uneven frame times (hitches included), two seeds, small and full flocks: no two bodies
        // ever come closer than Gap, every sheep stays clear (props, moss) and in its patch, each one walks, rests and
        // turns, and a walking sheep faces where it goes (or backs along its heading on the strip).
        [Test] public void ALongWanderNeverOverlapsAndStaysOnTheMoss([Values(3,8)] int size,[Values(1,7)] int seed)
        {
            var flock=new Flock(size,seed);var rng=new System.Random(seed*31+size);
            var travelled=new float[size];var walking=new float[size];var yawSpan=new float[size];var startYaw=new float[size];
            for(int i=0;i<size;i++)startYaw[i]=flock.Yaw[i];
            float time=0,closest=float.MaxValue;int dancingAfter=0;
            const float Minutes=6;
            while(time<Minutes*60)
            {
                float dt=rng.NextDouble()<.01?.25f:(float)(1/90d+rng.NextDouble()*(1/30d-1/90d));
                var before=(Vector2[])flock.Position.Clone();
                flock.Step(dt);time+=Mathf.Min(dt,.1f);
                for(int i=0;i<size;i++)
                {
                    var p=flock.Position[i];float yaw=flock.Yaw[i];
                    Assert.IsTrue(Flock.Clear(p,yaw),$"sheep {i} at {p} yaw {yaw:F0}, {time:F1} s: clear");
                    Assert.IsTrue(flock.InPatch(i,p,.05f+1e-4f),$"sheep {i} in its patch ({Patches[i].Where})");
                    float moved=Vector2.Distance(before[i],p);travelled[i]+=moved;
                    if(flock.Moving(i))walking[i]+=Mathf.Min(dt,.1f);
                    yawSpan[i]=Mathf.Max(yawSpan[i],Mathf.Abs(Mathf.DeltaAngle(startYaw[i],yaw)));
                    if(moved>1e-5f)
                    {
                        var way=(p-before[i]).normalized;float off=Vector2.Angle(Flock.Heading(yaw),way);
                        if(flock.Backing(i))off=180-off;
                        Assert.LessOrEqual(off,Flock.FacingSlack+1.5f,$"sheep {i} faces the way it goes"+(flock.Backing(i)?" (backing)":""));
                    }
                    for(int j=0;j<i;j++)
                    {
                        float gap=Flock.BodyGap(p,yaw,flock.Position[j],flock.Yaw[j]);closest=Mathf.Min(closest,gap);
                        Assert.GreaterOrEqual(gap,Flock.Gap-1e-4f,$"sheep {i} and {j} at {time:F1} s");
                    }
                    if(time>Flock.DanceSeconds+3 && flock.State[i]==Flock.Mode.Dance)dancingAfter++;
                }
            }
            TestContext.WriteLine($"size {size} seed {seed}: closest {closest:F3}, blocks {flock.Blocks}, travelled "+string.Join(" ",travelled.Select(d=>d.ToString("F1")))+", walking% "+string.Join(" ",walking.Select(w=>(100*w/time).ToString("F0"))));
            Assert.AreEqual(0,dancingAfter,"the gather dance ends");
            for(int i=0;i<size;i++)
            {
                Assert.Greater(travelled[i],Minutes*.15f,Patches[i].Where+": wanders");
                Assert.Greater(walking[i]/time,.04f,Patches[i].Where+": walks some");
                Assert.Less(walking[i]/time,.5f,Patches[i].Where+": rests more than it walks");
                if(i>=2)Assert.Greater(yawSpan[i],90,Patches[i].Where+": turns round");
            }
            Assert.Less(flock.Blocks,size*Minutes*4,"rarely stopped short");
        }

        // A pat stops a walking sheep where it is, for a moment.
        [Test] public void APatStopsAWalkingSheep()
        {
            var flock=new Flock(8,3);int i=-1;float time=0;
            while(i<0 && time<60){flock.Step(1/60f);time+=1/60f;for(int k=0;k<8;k++)if(flock.State[k]==Flock.Mode.Walk && flock.Moving(k)){i=k;break;}}
            Assert.GreaterOrEqual(i,0,"someone walks within a minute");
            flock.Pet(i);var at=flock.Position[i];
            for(int f=0;f<60;f++){flock.Step(1/60f);Assert.AreEqual(at,flock.Position[i],"stands for its pat");}
            Assert.AreEqual(Flock.Mode.Graze,flock.State[i]);
        }

        [Test] public void EachLevelsSavedSheepAddUpForTheFinale()
        {
            var run=new FireRun(true);int expected=0;
            for(int stage=0;stage<run.StageCount;stage++)
            {
                Assert.True(run.StartStage());
                run.ApplyWater(Vector3.zero,10000,100);run.EvacuateSafeAnimals();
                Assert.That(run.Phase,Is.EqualTo(FirePhase.Cleared).Or.EqualTo(FirePhase.Won));
                Assert.AreEqual(run.AnimalsSafe,run.SheepSavedAt(stage),"stage "+stage);
                expected+=run.AnimalsSafe;
            }
            Assert.AreEqual(FirePhase.Won,run.Phase);
            Assert.AreEqual(expected,run.SheepSavedTotal);Assert.Greater(expected,0);
            Assert.AreEqual(0,run.SheepSavedAt(-1));Assert.AreEqual(0,run.SheepSavedAt(99));
        }
    }
}
