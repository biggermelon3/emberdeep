using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // LoopSpec §3.2 / §3.7. The visible shape of every water target goddess water flies through (owner 2026-12-03): each
    // tree's trunk and crown, measured from its view's meshes, and each sheep's wool and flames. FireRescueGame hands them to
    // WaterJet.Bodies every frame, so the stream waters every tree and sheep it crosses on the way to the board.
    // Gone with that rule: the 2026-11-22 aim assist (Pick / ArcTarget / ArcTargetSheep snapped the arc onto the aimed tree
    // or burning sheep; root pass, eye block, sticky pick) and the 2026-11-28 first hit (Cast: the stream stopped on the
    // first crown, sheep or trunk the palm ray met). The palm ray now always lands on the board (EmberdeepPalmGesture).
    // Arena units throughout (x FireMiniature.Scale = metres), so it holds on a tilted board.
    public sealed class EmberdeepPalmAim
    {
        // *tune* Trunk: a cylinder up to the crown. A burning crown is crossed up to its flames (and the readout pin's foot).
        public const float TrunkRadius=.2f;
        public const float FireTop=.5f;
        // Sheep, from its ground point: wool body and head (EmberdeepSheepView kit at .65: up to ~.64 high, ~.4 half length)
        // and, on fire, its three flame tongues (FireRescueVfx: +-.18 out, tops ~1.1 high), as one upright cylinder.
        public const float SheepBodyRadius=.32f,SheepBodyTop=.64f,SheepTop=1.1f;
        // A tree with no measured view (the level bot, EditMode): the art's typical crown, root-relative. Measured over the
        // six levels' tree views 2026-12-03 (EmberdeepPalmAimPlayTests.TreeShapesMatchTheTypicalCrown: 91 views, mean crown
        // .66-2.35, r .82).
        public static readonly Volume Typical=new Volume{CrownLow=.66f,Top=2.35f,CrownRadius=.82f};

        public struct Volume {public Vector3 Base;public float CrownLow,Top,CrownRadius;public bool Measured;}
        Volume[] volumes=System.Array.Empty<Volume>();
        public int Count=>volumes.Length;
        public Volume this[int i]=>volumes[i];

        // Measures each tree view (mesh bounds in arena space; the widest renderer is the crown, as EmberdeepTreeReadout).
        public void Build(Transform arena,IReadOnlyList<Transform> roots)
        {
            int n=roots?.Count??0;volumes=new Volume[n];
            for(int i=0;i<n;i++)
            {
                var root=roots[i];var v=Typical;
                if(!root || !arena){volumes[i]=v;continue;}
                v.Base=arena.InverseTransformPoint(root.position);float widest=-1;
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh=filter.sharedMesh;if(!mesh)continue;var b=mesh.bounds;
                    var min=Vector3.one*float.MaxValue;var max=-min;
                    for(int c=0;c<8;c++)
                    {
                        var corner=b.center+Vector3.Scale(b.extents,new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1));
                        var local=arena.InverseTransformPoint(filter.transform.TransformPoint(corner))-v.Base;
                        min=Vector3.Min(min,local);max=Vector3.Max(max,local);
                    }
                    float half=Mathf.Max(max.x-min.x,max.z-min.z)*.5f;
                    if(half>widest){widest=half;v.CrownLow=Mathf.Max(0,min.y);v.Top=max.y;v.CrownRadius=half;v.Measured=true;}
                }
                volumes[i]=v;
            }
        }

        // The goddess-water bodies for this frame, laid out like FireRescueGame.UpdateTargets' water targets: the trees, then
        // the props (solid: cabins and towers still stop water and take it themselves), then the sheep. shapes: the measured
        // tree views (null or short: Unmeasured). bodies is reused when its length fits.
        public static WaterJet.Body[] Fill(WaterJet.Body[] bodies,FireRun run,EmberdeepPalmAim shapes)
        {
            int trees=run.Trees.Length,props=run.Props.Length,count=trees+props+run.Animals.Length;
            if(bodies==null || bodies.Length!=count)bodies=new WaterJet.Body[count];
            for(int i=0;i<trees;i++)bodies[i]=TreeBody(run.Trees[i],shapes!=null && i<shapes.Count?shapes[i]:Unmeasured(run,i));
            for(int i=0;i<props;i++)bodies[trees+i]=default;
            for(int i=0;i<run.Animals.Length;i++)bodies[trees+props+i]=SheepBody(run.Animals[i]);
            return bodies;
        }
        // A tree with no view (the level bot). Item 4 (2026-12-06): its look's crown (EmberdeepTreeLook.Volume), the one the
        // fireground measures, so the bot flies through the trees as they stand. BotTypicalCrowns: the 12-05 bot model, one
        // Typical crown for every tree (scaled by its Height), which the pars up to 12-05 were measured with.
        // EmberdeepTreeLook.Off: Typical (exactly as before).
        public static bool BotTypicalCrowns;
        public static Volume Unmeasured(FireRun run,int i)
        {
            if(EmberdeepTreeLook.Off)return Typical;
            if(!BotTypicalCrowns)return EmberdeepTreeLook.Volume(run.TreeLook(i));
            float h=i>=0 && i<run.Trees.Length?run.Trees[i].Height:1;
            return new Volume{CrownLow=Typical.CrownLow*h,Top=Typical.Top*h,CrownRadius=Typical.CrownRadius};
        }
        // A standing tree: trunk + crown (+ flames while burning), on its sim ground point. Burnt and dug trees: nothing to
        // cross (the water flies on), as for the old first hit.
        public static WaterJet.Body TreeBody(FireRun.Tree tree,Volume shape)
        {
            var body=new WaterJet.Body{Through=true};
            if(tree==null || tree.State==TreeState.Burnt || tree.State==TreeState.Cleared)return body;
            body.Base=tree.Position-Vector3.up*FireRun.TrunkColumn;
            body.CoreRadius=TrunkRadius;body.CoreTop=Mathf.Max(.05f,shape.CrownLow);
            body.ShellRadius=shape.CrownRadius;body.ShellLow=shape.CrownLow;body.ShellTop=shape.Top+(tree.State==TreeState.Burning?FireTop:0);
            return body;
        }
        // A sheep on the board (waiting or running, not in a hand): its body, up to its flames while it burns.
        public static WaterJet.Body SheepBody(FireRun.Animal a)
        {
            var body=new WaterJet.Body{Through=true};
            if(a==null || a.HeldBy>=0 || (a.State!=AnimalState.Waiting && a.State!=AnimalState.Running))return body;
            body.Base=a.Position;body.CoreRadius=SheepBodyRadius;body.CoreTop=a.OnFire?SheepTop:SheepBodyTop;
            return body;
        }
    }
}
