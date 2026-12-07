using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // The level gym's fire preview (Docs/Emberdeep/LevelGym.md): the level's fire run headless, nobody playing, and when
    // each field tile caught and charred. The window scrubs it on the board (tiles tinted by catch time). The burn limit is
    // lifted so the whole spread shows; LimitAt says when the real level would have been lost. Hints: the Plan hint pieces
    // are set first (what the level gate's bot does), so a designer sees what the towers hold back.
    public sealed class EmberdeepGymFire
    {
        public const float Step=.05f, MaxSeconds=300;
        // Per field tile (FireRun.Tiles index = board tile index): the fight second it caught (0: alight at the start) and
        // charred; PositiveInfinity: never. Fuel: a tree or grass tile.
        public float[] CatchAt=System.Array.Empty<float>(), BurntAt=System.Array.Empty<float>();
        public bool[] Fuel=System.Array.Empty<bool>(), Tree=System.Array.Empty<bool>();
        public Vector3[] Top=System.Array.Empty<Vector3>(); // tile top, arena space
        public float LimitAt=-1, End;
        public int Trees, TreesCaught, GrassCaught, GrassTiles, BurnLimit;
        public bool Hints;
        public string Error;
        public float FirstCatch=float.PositiveInfinity, LastCatch;
        // Catches over time (sorted), for the scrubber's ticks.
        public readonly List<float> Catches=new List<float>();

        public static EmberdeepGymFire Simulate(EmberdeepLevelAsset asset,int stage,bool hints,float maxSeconds=MaxSeconds)
        {
            var fire=new EmberdeepGymFire{Hints=hints,BurnLimit=asset.BurnLimit};
            EmberdeepLevel level;
            try{level=asset.ToLevel();_=level.Trees;}
            catch(System.ArgumentException e){fire.Error=e.Message;return fire;}
            level.BurnLimit=100000; // the whole spread; LimitAt marks the real limit
            FireRun run;
            try{run=EmberdeepLevelBot.Load(Mathf.Max(0,stage),level);}
            catch(System.Exception e){fire.Error="the level did not lay out: "+e.Message;return fire;}
            if(hints)EmberdeepLevelBot.PlaceHints(run,level,null,readGhost:false);
            int n=run.Tiles.Length;
            fire.CatchAt=new float[n];fire.BurntAt=new float[n];fire.Fuel=new bool[n];fire.Tree=new bool[n];fire.Top=new Vector3[n];
            for(int i=0;i<n;i++)
            {
                fire.CatchAt[i]=fire.BurntAt[i]=float.PositiveInfinity;
                var tile=run.Tiles[i];fire.Fuel[i]=tile.Kind==HexTileKind.Tree || tile.Kind==HexTileKind.Grass;fire.Tree[i]=tile.Kind==HexTileKind.Tree;
                var b=i<run.Board.Tiles.Length?run.Board.Tiles[i]:default;
                fire.Top[i]=new Vector3(tile.Position.x,i<run.Board.Tiles.Length?EmberdeepHexTileView.TopOf(b):EmberdeepHexTileView.Top,tile.Position.z);
                if(tile.Kind==HexTileKind.Grass)fire.GrassTiles++;
            }
            fire.Trees=run.Trees.Length;
            EmberdeepLevelBot.StartFight(run);
            float t=0;
            Record(fire,run,0);
            while(run.Phase==FirePhase.Fighting && t<maxSeconds)
            {
                run.Tick(Step,false);t+=Step;
                Record(fire,run,t);
                if(fire.LimitAt<0 && run.Burnt>=asset.BurnLimit)fire.LimitAt=t;
            }
            fire.End=t;
            for(int i=0;i<n;i++)if(fire.Fuel[i] && !float.IsPositiveInfinity(fire.CatchAt[i]))
            {
                fire.Catches.Add(fire.CatchAt[i]);
                if(fire.CatchAt[i]>0)fire.FirstCatch=Mathf.Min(fire.FirstCatch,fire.CatchAt[i]);
                fire.LastCatch=Mathf.Max(fire.LastCatch,fire.CatchAt[i]);
                if(run.Tiles[i].Kind==HexTileKind.Tree)fire.TreesCaught++;else fire.GrassCaught++;
            }
            fire.Catches.Sort();
            return fire;
        }
        static void Record(EmberdeepGymFire fire,FireRun run,float t)
        {
            for(int i=0;i<run.Tiles.Length;i++)
            {
                var tile=run.Tiles[i];FireRun.Tree fuel=null;
                if(tile.Kind==HexTileKind.Tree && tile.Cell>=0 && tile.Cell<run.Trees.Length)fuel=run.Trees[tile.Cell];
                else if(tile.Kind==HexTileKind.Grass){int g=tile.Cell-run.Trees.Length;if(g>=0 && g<run.Grass.Length)fuel=run.Grass[g];}
                if(fuel==null)continue;
                if(float.IsPositiveInfinity(fire.CatchAt[i]) && (fuel.State==TreeState.Burning || fuel.State==TreeState.Burnt))fire.CatchAt[i]=t;
                if(float.IsPositiveInfinity(fire.BurntAt[i]) && fuel.State==TreeState.Burnt)fire.BurntAt[i]=t;
            }
        }
        // A tile's state at a scrub time: 0 not caught (yet), 1 burning, 2 burnt.
        public int StateAt(int tile,float t)=>t>=BurntAt[tile]?2:t>=CatchAt[tile]?1:0;
        public int BurningAt(float t){int n=0;for(int i=0;i<CatchAt.Length;i++)if(StateAt(i,t)==1)n++;return n;}
        public int BurntTreesAt(float t){int n=0;for(int i=0;i<BurntAt.Length;i++)if(Tree[i] && t>=BurntAt[i])n++;return n;}
    }
}
