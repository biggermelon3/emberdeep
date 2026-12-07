using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // Owner 2026-12-03 (LoopSpec §3.2): goddess water is not blocked by trees. Without a scene: two trees in one column of
    // the compact board, Broadleaf-shaped (bare trunk to 1.0 units, crown 1.0-1.96), measured by EmberdeepPalmAim as the
    // fireground measures its views. The seated left palm aims at the board just before the back tree's trunk; the stream
    // flies through the front crown (that tree takes the water) and lands at the back root (the back tree takes the splash).
    // Each tree and sheep takes each packet's water once. The scene sweep is EmberdeepPalmAimPlayTests.
    public sealed class EmberdeepPalmAimTests
    {
        const float Speed=FireRescueGame.PalmWaterSpeed,Range=1.12f,Radius=.82f;
        static GameObject Board(float tilt,out Transform arena,out FireRun.Tree[] trees,out Vector3[] targets,out WaterJet.Body[] bodies)
        {
            var go=new GameObject("Palm aim board");arena=go.transform;arena.localScale=Vector3.one*FireMiniature.Scale;
            arena.SetPositionAndRotation(new Vector3(0,.8f,.16f),Quaternion.Euler(-tilt,0,0));
            trees=new[]{new FireRun.Tree{Position=new Vector3(0,.7f,3),State=TreeState.Burning,Heat=50},new FireRun.Tree{Position=new Vector3(0,.7f,4.15f),State=TreeState.Burning,Heat=50}};
            var roots=new Transform[trees.Length];targets=new Vector3[trees.Length];
            for(int i=0;i<trees.Length;i++)
            {
                roots[i]=new GameObject("Tree "+i).transform;roots[i].SetParent(arena,false);roots[i].localPosition=trees[i].Position-Vector3.up*.7f;
                Part(roots[i],new Vector3(0,1.48f,0),new Vector3(1.16f,.96f,1.16f)); // crown
                Part(roots[i],new Vector3(0,.5f,0),new Vector3(.18f,1,.18f));        // trunk
                targets[i]=arena.TransformPoint(trees[i].Position);
            }
            var shapes=new EmberdeepPalmAim();shapes.Build(arena,roots);
            Assert.True(shapes[0].Measured);Assert.AreEqual(1,shapes[0].CrownLow,.01f);Assert.AreEqual(1.96f,shapes[0].Top,.01f);
            bodies=new WaterJet.Body[trees.Length];for(int i=0;i<trees.Length;i++)bodies[i]=EmberdeepPalmAim.TreeBody(trees[i],shapes[i]);
            return go;
        }
        static void Part(Transform root,Vector3 at,Vector3 size)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(root,false);part.transform.localPosition=at;part.transform.localScale=size;
        }
        // A seated left water palm 32 cm over the board top (the real ones sit 30-40 cm over it), 18 cm before the front row
        // and 5 cm to the left of the column.
        static Vector3 Palm(Transform arena)
        {
            var flat=Vector3.ProjectOnPlane(arena.forward,Vector3.up).normalized;
            return arena.TransformPoint(new Vector3(0,0,3))+Vector3.up*.32f-flat*.18f-Vector3.Cross(Vector3.up,flat)*.05f;
        }
        // Water each target takes from the live jet, as FireRescueGame.OnWaterImpact hands it to FireRun: a crossing to that
        // target alone, a splash to every tree in reach (column rule) it has not watered on the way. landed: all water sprayed.
        static float[] Spray(Vector3 origin,Vector3 velocity,Transform arena,Vector3[] targets,WaterJet.Body[] bodies,FireRun.Tree[] trees,out float landed,
            FireDelivery delivery=FireDelivery.Foam,bool magic=true)
        {
            var given=new float[targets.Length];float sum=0;
            var jet=new WaterJet{Bodies=bodies};
            void Impact(WaterJet.Impact h)
            {
                if(h.Passing){given[h.Tree]+=h.Amount;return;}
                sum+=h.Amount;var local=arena.InverseTransformPoint(h.Point);
                for(int i=0;i<trees.Length;i++)if(!h.Watered.Has(i) && FireRun.WaterReaches(trees[i],local,Radius,true))given[i]+=h.Amount;
            }
            for(int f=0;f<10;f++)jet.Step(1/72f,origin,velocity,1,Range,arena,targets,Impact,Radius,3,0,delivery,magic);
            for(int f=0;f<120 && jet.Count>0;f++)jet.Step(1/72f,origin,velocity,0,Range,arena,targets,Impact,Radius,3,0,delivery,magic);
            Assert.Zero(jet.Count,"every packet landed");
            landed=sum;return given;
        }

        [Test] public void AStreamAimedPastAFrontCrownWatersTheFrontTreeAndTheAimedBackTree([Values(0f,30f)] float tilt)
        {
            var go=Board(tilt,out var arena,out var trees,out var targets,out var bodies);
            try
            {
                // The board just before the back trunk, aimed from a seated palm whose line to it runs through the front crown's
                // middle (~.28 m over the board, ~.1 m before the front row, on both boards).
                var local=new Vector3(0,0,4.15f-.25f);var palm=local+(new Vector3(0,1.48f,3)-local)*2.4f;
                var origin=arena.TransformPoint(palm);var ground=arena.TransformPoint(local);
                var velocity=WaterJet.AimVelocity(origin,ground,Speed);
                var crossed=new List<int>();
                Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out var hit,bodies,crossed),"it lands");
                Assert.AreEqual(-1,hit.Tree,"on the board, not on a crown");
                Assert.Less(Vector3.Distance(hit.Point,ground),.004f,"where the palm aimed");
                Assert.Contains(0,crossed,"it flies through the front crown");
                bool back=crossed.Contains(1) || (!hit.Watered.Has(1) && FireRun.WaterReaches(trees[1],arena.InverseTransformPoint(hit.Point),Radius,true));
                Assert.True(back,"the aimed back tree takes it too");
                // The live packets do exactly what the prediction says, and each tree takes each packet once.
                var given=Spray(origin,velocity,arena,targets,bodies,trees,out float landed);
                Assert.Greater(landed,0);
                Assert.AreEqual(landed,given[0],1e-3f,"the front tree: all of it, once");
                Assert.AreEqual(landed,given[1],1e-3f,"the back tree: all of it, once");
                // The 2026-11-28 stream (every target solid) stopped on what stood in the way.
                Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out var solid));
                TestContext.WriteLine($"tilt {tilt}: crossed [{string.Join(",",crossed)}], lands {arena.InverseTransformPoint(hit.Point)}; solid stream stops on target {solid.Tree}");
            }
            finally{Object.DestroyImmediate(go);}
        }
        [Test] public void ToolsBoltsOrbsAndBodilessJetsKeepSolidTargets()
        {
            var go=Board(0,out var arena,out var trees,out var targets,out var bodies);
            try
            {
                // Straight at the front tree's water sphere.
                var origin=Palm(arena);var velocity=WaterJet.AimVelocity(origin,targets[0],Speed);
                Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out var solid));Assert.AreEqual(0,solid.Tree,"solid: its sphere stops it");
                var crossed=new List<int>();
                Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out var through,bodies,crossed));
                Assert.AreNotEqual(0,through.Tree,"goddess water flies on");Assert.Contains(0,crossed);
                foreach(var (delivery,magic,name) in new[]{(FireDelivery.Pulse,false,"tool"),(FireDelivery.Charge,true,"bolt/orb"),(FireDelivery.Fan,false,"legacy fan tool")})
                {
                    var hits=new List<WaterJet.Impact>();var jet=new WaterJet{Bodies=bodies};
                    for(int f=0;f<60;f++)jet.Step(1/72f,origin,f<3?velocity:Vector3.zero,f<3?1:0,Range,arena,targets,hits.Add,Radius,1,0,delivery,magic);
                    Assert.IsNotEmpty(hits,name);
                    foreach(var h in hits){Assert.False(h.Passing,name);Assert.AreEqual(0,h.Tree,name+" stops on the sphere");}
                }
                // A goddess jet without bodies (the camp, the legacy flow) also keeps the spheres.
                var camp=new List<WaterJet.Impact>();var bare=new WaterJet();
                for(int f=0;f<60;f++)bare.Step(1/72f,origin,f<3?velocity:Vector3.zero,f<3?1:0,Range,arena,targets,camp.Add,Radius,3,0,FireDelivery.Foam,true);
                Assert.IsNotEmpty(camp);foreach(var h in camp){Assert.False(h.Passing);Assert.AreEqual(0,h.Tree);}
                Assert.True(WaterJet.PassesThrough(FireDelivery.Fan,true),"the Rain Fan passes through like the palm");
            }
            finally{Object.DestroyImmediate(go);}
        }
        [Test] public void BurntTreesHaveNothingToCrossAndSolidBodiesStillStopWater()
        {
            var go=Board(0,out var arena,out var trees,out var targets,out var bodies);
            try
            {
                var origin=Palm(arena);var velocity=WaterJet.AimVelocity(origin,targets[0],Speed);var crossed=new List<int>();
                trees[0].State=TreeState.Burnt;bodies[0]=EmberdeepPalmAim.TreeBody(trees[0],EmberdeepPalmAim.Typical);
                Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out _,bodies,crossed));Assert.False(crossed.Contains(0),"a burnt tree: nothing to water");
                trees[0].State=TreeState.Cleared;bodies[0]=EmberdeepPalmAim.TreeBody(trees[0],EmberdeepPalmAim.Typical);
                Assert.Zero(bodies[0].CoreRadius+bodies[0].ShellRadius,"a dug tree: gone");
                bodies[0]=default; // not Through: a cabin or a tower
                Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out var hit,bodies,crossed));Assert.AreEqual(0,hit.Tree,"a solid body's sphere stops goddess water");
                // Sheep: on the board a body (up to its flames while burning); in a hand or off the board nothing.
                var a=new FireRun.Animal{Position=new Vector3(1,0,5),State=AnimalState.Waiting};
                Assert.AreEqual(EmberdeepPalmAim.SheepBodyTop,EmberdeepPalmAim.SheepBody(a).CoreTop);
                a.OnFire=true;Assert.AreEqual(EmberdeepPalmAim.SheepTop,EmberdeepPalmAim.SheepBody(a).CoreTop);
                a.HeldBy=0;Assert.Zero(EmberdeepPalmAim.SheepBody(a).CoreRadius);a.HeldBy=-1;
                a.State=AnimalState.Rescued;Assert.Zero(EmberdeepPalmAim.SheepBody(a).CoreRadius);
            }
            finally{Object.DestroyImmediate(go);}
        }

        // On a real level's sim: one packet, aimed so it flies through a burning tree's crown and trunk and splashes at its
        // root (in its reach), takes exactly one share off that tree's heat. Same for a burning sheep (its wetness).
        [Test] public void APacketWatersEachTreeAndSheepItCrossesOnce()
        {
            var run=EmberdeepLevelBot.Load(0);EmberdeepLevelBot.StartFight(run);
            foreach(var t in run.Trees)if(t.State==TreeState.Burning){t.State=TreeState.Safe;t.Heat=0;}
            var go=new GameObject("Level arena");var arena=go.transform;arena.localScale=Vector3.one*FireMiniature.Scale;
            try
            {
                int k=run.Trees.Length/2;var tree=run.Trees[k];tree.State=TreeState.Burning;tree.Heat=100;
                var ground=tree.Position-Vector3.up*FireRun.TrunkColumn;
                float drop=OnePacket(run,arena,ground+new Vector3(0,4.5f,-1.2f),ground+new Vector3(0,0,-.15f),out var crossed);
                Assert.Contains(k,crossed,"it flies through the tree");
                Assert.AreEqual(100-drop,tree.Heat,1e-4f,"one share, not two (the splash at its root skips it)");

                var sheep=run.Animals[0];sheep.OnFire=true;sheep.Wetness=0;sheep.State=AnimalState.Waiting;
                var at=sheep.Position;
                float amount=OnePacket(run,arena,at+new Vector3(0,4.5f,-1.2f),at+new Vector3(0,0,-.1f),out crossed);
                Assert.Contains(run.SheepTarget(0),crossed,"it flies through the sheep");
                Assert.False(sheep.OnFire,"put out");
                Assert.AreEqual(amount*.4f,sheep.Wetness,1e-4f,"one share, not two");
            }
            finally{Object.DestroyImmediate(go);}
        }
        // Fires exactly one goddess packet (arena-local from/to) through the level's bodies, applying its impacts as
        // FireRescueGame.OnWaterImpact does. Returns its amount; crossed: what the prediction says it flies through.
        static float OnePacket(FireRun run,Transform arena,Vector3 from,Vector3 to,out List<int> crossed)
        {
            var targets=new Vector3[run.Trees.Length+run.Props.Length+run.Animals.Length];
            for(int i=0;i<run.Trees.Length;i++)targets[i]=arena.TransformPoint(run.Trees[i].Position);
            for(int i=0;i<run.Props.Length;i++)targets[run.Trees.Length+i]=arena.TransformPoint(run.Props[i].Position);
            for(int i=0;i<run.Animals.Length;i++)targets[run.SheepTarget(i)]=arena.TransformPoint(run.Animals[i].Position+Vector3.up*FireRun.AnimalHeight);
            var bodies=EmberdeepPalmAim.Fill(null,run,null);
            var origin=arena.TransformPoint(from);var velocity=WaterJet.AimVelocity(origin,arena.TransformPoint(to),Speed);
            crossed=new List<int>();Assert.True(WaterJet.Predict(origin,velocity,Range,arena,targets,out _,bodies,crossed));
            const float Amount=2;int splashes=0;
            void Apply(WaterJet.Impact h)
            {
                if(h.Passing){run.ApplyPassingWater(h.Tree,h.Amount,h.Wetness);return;}
                splashes++;run.ApplyWater(arena.InverseTransformPoint(h.Point),h.Amount,h.Radius,h.Wetness,true,h.Watered);
            }
            var jet=new WaterJet{Bodies=bodies};
            jet.Emit(1/160f,origin,velocity,Amount,Range,arena,targets,Apply,Radius,3,0,FireDelivery.Foam,true);
            Assert.LessOrEqual(jet.Count,1,"one packet");
            for(int f=0;f<200 && jet.Count>0;f++)jet.Step(1/72f,origin,velocity,0,Range,arena,targets,Apply,Radius,3,0,FireDelivery.Foam,true);
            Assert.AreEqual(1,splashes,"it landed once");
            return Amount;
        }
    }
}
