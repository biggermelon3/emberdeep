using UnityEngine;
using UnityEngine.InputSystem;

namespace FireRescue
{
    // Workstream C, LoopSpec §4.6: tree tint, burning readout and see-through fade. The tree build
    // and refresh regions of FireRescueGame.cs call in here. The tint API (_Heat/_Wetness/_Scorch on
    // a MaterialPropertyBlock, plus _Fade) is stable; the aim highlight draws its own mesh.
    public sealed partial class FireRescueGame
    {
        EmberdeepTreeReadout treeReadout;
        public EmberdeepTreeReadout TreeReadout=>treeReadout;
        // Workstream L2 (§4.1-4.4): grass patches and the rooster weathervane. Both persist across
        // incidents (pooled); only their content is rebuilt.
        EmberdeepGrassView grassView;
        EmberdeepWeathervane weathervane;
        // Hex tiles (2026-12-02): the level's tile plates, pooled like the grass.
        EmberdeepHexTileView hexTiles;
        public EmberdeepHexTileView HexTiles=>hexTiles;
        public EmberdeepGrassView GrassView=>grassView;
        public EmberdeepWeathervane Weathervane=>weathervane;
        int boardCueFrame=-1;

        void BuildTreeReadout()
        {
            if(!treeReadout){treeReadout=new GameObject("Tree readability").AddComponent<EmberdeepTreeReadout>();treeReadout.transform.SetParent(transform,false);}
            var roots=new Transform[trees.Count];var parts=new Renderer[trees.Count][];
            for(int i=0;i<trees.Count;i++){roots[i]=trees[i].Root;parts[i]=trees[i].Authored??new[]{trees[i].Leaves,trees[i].Trunk};}
            treeReadout.Build(Run,roots,parts);
            // Item 4: the kit trees' crowns are known exactly from their looks (the measure skews on the tilted board).
            // EmberdeepTreeLook.Off (A/B): the 12-05 measure, as before.
            if(!EmberdeepTreeLook.Off)for(int i=0;i<trees.Count;i++)if(trees[i].Crown){var v=EmberdeepTreeLook.Volume(Run.TreeLook(i));treeReadout.SetShape(i,v.CrownLow,v.Top,v.CrownRadius);}
            BuildBoardCues();
        }

        void BuildBoardCues()
        {
            if(!Arena)return;
            if(!hexTiles){hexTiles=new GameObject("Hex tiles").AddComponent<EmberdeepHexTileView>();hexTiles.transform.SetParent(Arena,false);}
            hexTiles.Build(Run);
            if(!grassView){grassView=new GameObject("Grass patches").AddComponent<EmberdeepGrassView>();grassView.transform.SetParent(Arena,false);}
            grassView.Build(Run);
            if(!weathervane){weathervane=new GameObject("Rooster weathervane").AddComponent<EmberdeepWeathervane>();weathervane.Build(Arena);}
            weathervane.gameObject.SetActive(Run.WindyLevel); // calm levels (before WINDY RIDGE) have no vane
            weathervane.Place(Run);weathervane.Settle(Run);
            DressBoard();
        }

        // Hex board (item 4, 2026-12-03): no free decor. Every level, the rim grove's trees and the terrain's rim growth and
        // lanterns (EmberdeepBoardFit.PlaceDecor) each stand on a border lawn tile's centre (EmberdeepHexBoard.DecorSlots),
        // the grove first, or are hidden. D2 (2026-12-04): on the tile's top (border lawn sits a little under the field),
        // since the terrain they were cut from is hidden.
        Transform rimGrove;
        readonly System.Collections.Generic.Dictionary<Transform,Vector3> groveAuthored=new System.Collections.Generic.Dictionary<Transform,Vector3>();
        readonly System.Collections.Generic.List<Vector2> decorSlots=new System.Collections.Generic.List<Vector2>();
        readonly System.Collections.Generic.List<float> decorLifts=new System.Collections.Generic.List<float>();
        // A grove tree moves at most GroveShift to its tile, and never inward or back: its canopy was placed clear of the
        // between-level panels from the tilted seat (EmberdeepBoardLayout.RimGrove; EmberdeepUpgradeScreensPlayTests), so it
        // may only go outward (|x| no smaller) or nearer the player (z no larger). No such tile: it is hidden.
        public const float GroveShift=1.2f;
        static bool GroveSlotOk(Vector3 authored,Vector2 slot)=>Mathf.Abs(slot.x)>=Mathf.Abs(authored.x)-.05f && slot.y<=authored.z+.05f;
        void DressBoard()
        {
            if(!Run.CompactBoard || EmberdeepHexTileView.LegacyLook)return;
            var board=Run.Board;decorSlots.Clear();decorLifts.Clear();
            // Each on its own tile's top (DecorSlots are border lawn tiles; heights 2026-12-05: each its own lift).
            foreach(int i in board.DecorSlots){var p=board.Tiles[i].Position;decorSlots.Add(new Vector2(p.x,p.z));decorLifts.Add(EmberdeepHexTileView.TopOf(board.Tiles[i]));}
            var taken=new bool[decorSlots.Count];
            // A tower spot touching the field (tile centres, ember-towers3 2026-12-05) stays free of rim decor. Round 3: the
            // outer border's lawn and rock are spots too; decor still dresses them, and a tile it stands on takes no tower
            // (FireRun.BlockTiles, below).
            for(int s=0;s<decorSlots.Count;s++)
            {
                int spot=Run.SpotOfTile(board.DecorSlots[s]);
                if(spot>=0 && Run.SpotNeighbours(spot).Length>0)taken[s]=true;
            }
            var reserved=(bool[])taken.Clone();
            if(!rimGrove)rimGrove=Arena.Find("Decorative healthy rim grove");
            if(rimGrove)
            {
                foreach(Transform tree in rimGrove)if(!groveAuthored.ContainsKey(tree))groveAuthored[tree]=tree.localPosition;
                foreach(Transform tree in rimGrove)
                {
                    var at=groveAuthored[tree];int best=-1;float bestD=GroveShift;
                    for(int s=0;s<decorSlots.Count;s++)
                    {
                        if(taken[s] || !GroveSlotOk(at,decorSlots[s]))continue;float d=Vector2.Distance(decorSlots[s],new Vector2(at.x,at.z));
                        if(d<bestD){bestD=d;best=s;}
                    }
                    tree.gameObject.SetActive(best>=0);
                    if(best<0)continue;
                    taken[best]=true;tree.localPosition=new Vector3(decorSlots[best].x,at.y+decorLifts[best],decorSlots[best].y);
                }
            }
            if(BoardFit)BoardFit.PlaceDecor(decorSlots,taken,decorLifts);
            // Every slot that got a grove tree or a decor cluster blocks a tower.
            var blocked=new System.Collections.Generic.List<int>();
            for(int s=0;s<decorSlots.Count;s++)
            {
                bool used=taken[s] && !reserved[s];
                if(!used && BoardFit)foreach(var at in BoardFit.PlacedAt)if((at-decorSlots[s]).sqrMagnitude<.0025f){used=true;break;}
                if(used)blocked.Add(board.DecorSlots[s]);
            }
            Run.BlockTiles(board,blocked);
        }

        void RefreshTrees()
        {
            if(treeReadout && Player && Arena)treeReadout.Tick(Run,Arena,Player.ViewCamera,Effects,TreeAimPoint(out var aim),aim);
            float pulse=treeReadout?treeReadout.Pulse:1;
            if(boardCueFrame!=Time.frameCount)
            {
                boardCueFrame=Time.frameCount;
                if(hexTiles)hexTiles.Tick(Run,pulse);
                if(grassView)grassView.Tick(Run,pulse);
                if(weathervane && weathervane.gameObject.activeSelf)weathervane.Tick(Run,Time.unscaledDeltaTime);
                if(weathervane && weathervane.gameObject.activeSelf && treeReadout && Player && Player.ViewCamera && Arena) // over the crowns (2026-12-06)
                    weathervane.Clear(treeReadout.SightClearAt(Arena,Arena.InverseTransformPoint(Player.ViewCamera.transform.position),weathervane.PivotAtRest,EmberdeepWeathervane.SightLateral),Time.unscaledDeltaTime);
            }
            for(int i=0;i<trees.Count && i<Run.Trees.Length;i++)
            {
                var tree=trees[i];var data=Run.Trees[i];bool burning=data.State==TreeState.Burning;
                if(tree.Authored!=null)
                {
                    // A low-heat tree keeps its underside fire-glow until Heat reaches 0.
                    float heat=burning?Mathf.Lerp(EmberdeepTreeReadout.MinimumHeatTint,1,Mathf.Clamp01(data.Heat/100)):0;
                    tint.Clear();tint.SetFloat("_Heat",heat);
                    // Board rules: looks wet exactly while it is protected from catching (§4.3).
                    tint.SetFloat("_Wetness",Run.BoardRules?EmberdeepBoardTuning.WetLook(data.Wetness):Mathf.Clamp01(data.Wetness));
                    tint.SetFloat("_Ember",EmberdeepGrassView.Ember(Run,i,pulse));
                    tint.SetFloat("_Scorch",data.State==TreeState.Burnt?1:data.State==TreeState.Saved?.12f:0);
                    tint.SetFloat("_Fade",treeReadout?treeReadout.FadeOf(i):0);
                    foreach(var renderer in tree.Authored)if(renderer!=tree.Crown)renderer.SetPropertyBlock(tint);
                    // Item 4: the crown takes the same state plus its look's pigment, one block per crown material (tint
                    // keeps that pigment until the next Clear).
                    if(tree.Crown)EmberdeepTreeLook.TintCrown(tree.Crown,tint,tree.CrownColors);
                }
                else
                {
                    Tint(tree.Leaves,data.State==TreeState.Burnt?new Color(.13f,.12f,.10f):data.State==TreeState.Saved?new Color(.12f,.64f,.37f):new Color(.18f,.36f,.23f));
                    tree.Leaves.transform.localScale=new Vector3(.75f,1.05f,.75f)*(data.State==TreeState.Burnt?.35f:1)*data.Height;
                }
            }
        }

        // The point the water is aimed at, if any: palm aim in XR, the held tool's landing marker,
        // else the desktop mouse landing point while a fight is on.
        bool TreeAimPoint(out Vector3 aim)
        {
            aim=default;
            if(!Player || !Arena || ShopOpen || QuitConfirmationOpen)return false;
            if(palmMagic.Aiming){aim=palmMagic.Target;return true;}
            if(aimMarker && aimMarker.gameObject.activeSelf){aim=aimMarker.position;return true;}
            if(Player.IsXR || Mouse.current==null || Run.Phase!=FirePhase.Fighting)return false;
            aim=WaterJet.MouseGround(Player.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue()),Arena,Run.Board); // the palm water's ground aim (owner 2026-12-03)
            return true;
        }
    }
}
