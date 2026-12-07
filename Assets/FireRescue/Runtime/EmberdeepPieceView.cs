using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // LoopSpec §5 pieces + §11b Plan (workstream L3), presentation only (FireRun owns every rule):
    // - the piece tray: one row in the middle of the board's front lip, on the apron between the player and the front row
    //   (headset test 4, 2026-11-22: beside the board on the right it sat out of view and nobody saw the tower tip);
    // - the water towers: placeholder primitives, every object with a stable name for the art pass ("Piece tray",
    //   "Piece tower", "Placement ghost");
    // - the placement ghost in the middle of the tile under the carried tower (tile centres, ember-towers3 2026-12-05):
    //   green-white when it fits, with the tower's rain radius and the tile outlined; tower v2 (2026-12-04): amber where a
    //   neighbouring tile sits next to fire, red where one burns (still placeable; the warning pin is EmberdeepTreeReadout's);
    //   a tile a tower never takes (a tree, grass, a cabin, water) shows a red ghost and no rain ring;
    // - tower v2: the wind-up shake and creak, the scorch as its health drains, the collapse (crash, dust) and the charred
    //   stump ("Tower standing", "Tower stump");
    // - headset test 3: each tower's visible box for the hand grasp (GraspBox), the hover highlight on what a hand would
    //   take, and the tower tip (EmberdeepTowerTip, anchored by TipAnchor).
    // The excavator, the plane and their trench, line, strip and bomber went with ember-towers3 (cut 2026-11-22), and so
    // did the stone footings (a tile has one height).
    // Child of the arena: every position is in arena units. Lit clay and the veil shader, so none of it is greyed by the
    // Plan grade: in Plan, what you can pick up keeps its colour. Nothing shows outside Plan and Fight, nor while the
    // level select or the shop is open (Render with hidden, item 17).
    public sealed class EmberdeepPieceView : MonoBehaviour
    {
        // One row of slots, as many as the level hands out. Store build (owner, 2026-11-22): towers only, at most 3 + 2 SLOT
        // upgrades = 5. TrayWidth/TrayDepth are the widest tray.
        public const int MaxSlots=6;
        public const float SlotPitch=.9f,TrayRim=.1f,TrayDepth=1.0f,TrayInset=.12f,TrayScale=.8f,TrayLift=.12f;
        public const float TrayWidth=MaxSlots*SlotPitch+TrayRim*2;
        public static float FreeSide=>EmberdeepWaterHand.Left?1:-1;
        // The side the pump stands on for the current water hand (+1 right, -1 left).
        public static float PumpSideNow=>EmberdeepWaterTuning.PumpSide(EmberdeepWaterHand.Left);
        // Headset test 2026-11-22: the pump stands on the free-hand side and keeps the front corner (EmberdeepWaterTuning
        // PumpSideX/PumpForward). No tray slot stands within PumpKeepOut of the pump cap's axis (a fist's strike reach plus
        // a piece's grab reach, arena units), so a hammering fist never picks up a piece. The centred row clears it by
        // construction (its outer slot is ~2.75 units in from the pump's line); if a layout ever brought them together, the
        // tray would slide back just far enough. Only the tray's z moves.
        public static readonly float PumpKeepOut=(EmberdeepWaterTuning.StrikeRadius+EmberdeepPieceGrasp.GrabRadius)/FireMiniature.Scale+.05f;
        // Headset test 4 (2026-11-22): the tray is centred across the board, its row TrayInset in from the plinth's front
        // edge (in front of the creek and the front row), whichever hand holds the water. pumpSide: the pump's side.
        public static Vector3 TrayCentre(Bounds board,float pumpSide)
        {
            float x=board.center.x,z=board.min.z+TrayInset+TrayDepth*.5f;
            float outer=(MaxSlots-1)*.5f*SlotPitch;
            float dx=Mathf.Max(0,Mathf.Abs(pumpSide*EmberdeepWaterTuning.PumpSideX-x)-outer);
            float clear=Mathf.Sqrt(Mathf.Max(0,PumpKeepOut*PumpKeepOut-dx*dx));
            z=Mathf.Max(z,EmberdeepWaterTuning.PumpForward+clear);
            return new Vector3(x,board.max.y,z);
        }
        // Slot `slot` of a row of `slots`, centred on the tray. Slot 0 is on the water-hand side, so the last slots (towers
        // bought with SLOT) are nearest the free hand that places them.
        public static Vector3 SlotLocal(int slot,int slots,float freeSide)
        {
            slots=Mathf.Clamp(slots,1,MaxSlots);slot=Mathf.Clamp(slot,0,slots-1);
            return new Vector3(freeSide*(slot-(slots-1)*.5f)*SlotPitch,TrayLift,0);
        }
        // Slots this level's tray shows: one per tower.
        public static int Slots(FireRun run)=>run==null?1:Mathf.Clamp(run.Pieces.Length,1,MaxSlots);
        public static int PieceSlot(int piece)=>Mathf.Clamp(piece,0,MaxSlots-1);

        // What is being carried this frame (by a hand, the mouse or a test).
        public struct Carry
        {
            public int Id;            // piece index, or -1
            public Vector3 Local;     // arena-local position of the carried piece's base
            public int Spot;          // ghost spot (FireRun.Spots) or -1
            public int Tile;          // no spot under it: the board tile under it (FireRun.Board.Tiles; a red ghost), or -1
            public bool Valid;        // dropping now would place it
            public int Hover0,Hover1; // what each hand would take if it pinched or closed now (piece, or -1)
            public TowerRisk Risk;    // a carried tower: what it would face on the ghost spot (FireRun.TowerRiskAt)
            public static Carry None=>new Carry{Id=-1,Spot=-1,Tile=-1,Hover0=-1,Hover1=-1};
            public bool Hovered(int id)=>id>=0 && (Hover0==id || Hover1==id);
        }
        // Hover highlight (headset test 3): the piece a pinch or close would take grows a little, lifts, and wears a soft
        // gold glow with a ring at its foot.
        public const float HoverScale=1.1f,HoverLift=.06f;
        // The ghost tile's outline sits this much inside the tile's edge (a hex radius of .664).
        public const float GhostTileInset=.9f;

        FireRun run;FireRescueVfx effects;
        Material clay,veil;MaterialPropertyBlock block;
        Transform tray,piecesRoot,ghostRoot;
        Transform ghostTower,ghostRing,ghostTile;Renderer ghostTileFill,ghostTileEdge;
        readonly List<Transform> pieces=new List<Transform>();
        readonly List<Transform> rotors=new List<Transform>();
        readonly List<Renderer> tanks=new List<Renderer>(),rains=new List<Renderer>();
        // Tower v2: per piece its standing group, its stump, its parts with their own colours (the scorch tints toward
        // charred), and when it fell (-1 standing).
        readonly List<Transform> standing=new List<Transform>(),stumps=new List<Transform>();
        readonly List<Renderer[]> towerParts=new List<Renderer[]>();readonly List<Color[]> towerColours=new List<Color[]>();
        readonly List<float> fellAt=new List<float>();
        readonly List<Renderer> ghostRenderers=new List<Renderer>();
        // Each piece's visible box in its own root's space (unscaled piece units).
        readonly List<Bounds> pieceBounds=new List<Bounds>();
        readonly Transform[] hoverGlow=new Transform[2];readonly Renderer[] hoverColumn=new Renderer[2],hoverRing=new Renderer[2];
        EmberdeepTowerTip tip;
        Mesh ringMesh,hexFillMesh,hexEdgeMesh;
        AudioSource voice;
        float clock;

        public Transform Tray=>tray;
        // Owner 2026-11-28: TOWER HILL's Plan intro greys the board out and leaves the tray's tower in colour
        // (FireRescueGame.Spirit.cs): the clay draws after the board's dim veil (EmberdeepOutcomeView, queue 3000).
        public bool Spotlit {get;private set;}
        public void SetSpotlight(bool on){if(on==Spotlit || !clay)return;Spotlit=on;clay.renderQueue=on?EmberdeepWeathervane.SpotlitQueue:-1;}
        public Transform Piece(int i)=>i>=0 && i<pieces.Count?pieces[i]:null;
        public Transform Ghost=>ghostRoot;
        public bool GhostVisible=>ghostRoot && ghostRoot.gameObject.activeSelf;
        public bool GhostValid {get;private set;}
        public TowerRisk GhostRisk {get;private set;} // the tower ghost's warning as drawn
        // Where the ghost stands (arena units): the spot's or the refused tile's middle.
        public Vector3 GhostAt=>ghostRoot?ghostRoot.localPosition:Vector3.zero;
        public bool TrayVisible=>tray && tray.gameObject.activeInHierarchy;
        public float RingRadius {get;private set;}
        public EmberdeepTowerTip Tip=>tip;
        // Anything of the pieces drawn right now (tray, a tower, the ghost, a hover glow): tests of item 17 / 15.
        public bool AnyShown
        {
            get
            {
                if(TrayVisible || GhostVisible)return true;
                foreach(var p in pieces)if(p && p.gameObject.activeInHierarchy)return true;
                for(int h=0;h<2;h++)if(hoverGlow[h] && hoverGlow[h].gameObject.activeInHierarchy)return true;
                return false;
            }
        }
        // The hover glow drawn for this hand (piece, or -1): tests and captures.
        public int HoverShown(int hand)=>hand>=0 && hand<2 && hoverGlow[hand] && hoverGlow[hand].gameObject.activeSelf?shownHover[hand]:-1;
        readonly int[] shownHover={-1,-1};

        // ---- Grasp boxes (EmberdeepPieceGrasp) ------------------------------------------------------------------------
        // A tower's visible box in world space: the parts it shows in the tray or on the board (not the rain column).
        // Rotates and scales with the piece (tray scale, hover, the board's tilt).
        public EmberdeepPieceGrasp.Candidate GraspBox(int id)
        {
            var root=Piece(id);
            if(!root)return new EmberdeepPieceGrasp.Candidate(id,new Vector3(float.NaN,float.NaN,float.NaN));
            var b=id<pieceBounds.Count?pieceBounds[id]:new Bounds(Vector3.up*.5f,Vector3.one);
            var s=root.lossyScale;
            return new EmberdeepPieceGrasp.Candidate(id,root.TransformPoint(b.center),root.rotation,
                new Vector3(Mathf.Abs(b.extents.x*s.x),Mathf.Abs(b.extents.y*s.y),Mathf.Abs(b.extents.z*s.z)));
        }
        public Bounds LocalBox(int id)=>id>=0 && id<pieceBounds.Count?pieceBounds[id]:default;
        // Bounds of every mesh under root, in root's space; parts switched off under root (the rain, the stump) are left out.
        static Bounds MeasureLocal(Transform root)
        {
            bool any=false;var b=new Bounds();
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!mf.sharedMesh || HiddenBelow(mf.transform,root))continue;
                var m=root.worldToLocalMatrix*mf.transform.localToWorldMatrix;var mb=mf.sharedMesh.bounds;
                for(int c=0;c<8;c++)
                {
                    var p=m.MultiplyPoint3x4(mb.center+Vector3.Scale(mb.extents,new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1)));
                    if(!any){b=new Bounds(p,Vector3.zero);any=true;}else b.Encapsulate(p);
                }
            }
            return any?b:new Bounds(Vector3.up*.5f,Vector3.one);
        }
        static bool HiddenBelow(Transform t,Transform root){for(;t && t!=root;t=t.parent)if(!t.gameObject.activeSelf)return true;return false;}
        // Where the tower tip hangs: over the top of a tower's tray slot (world), whether or not it is in the slot now.
        public Vector3 TipAnchor(int piece)
        {
            var slot=tray.localPosition+SlotLocal(PieceSlot(piece),Slots(run),FreeSide);
            float top=piece<pieceBounds.Count?pieceBounds[piece].max.y:1.8f;
            return transform.TransformPoint(slot+Vector3.up*top*TrayScale);
        }

        public void Initialize(FireRescueVfx vfx)
        {
            effects=vfx;block=new MaterialPropertyBlock();
            var tutorial=Resources.Load<Shader>("EmberdeepTutorial");var veilShader=Resources.Load<Shader>("EmberdeepOutcomeVeil");
            clay=tutorial?new Material(tutorial){name="Piece clay"}:new Material(Shader.Find("Universal Render Pipeline/Unlit")){name="Piece clay"};
            veil=veilShader?new Material(veilShader){name="Piece ghost"}:new Material(clay){name="Piece ghost"};
            // Voices live on their own objects: they move to where the sound happens, the board pieces never do.
            voice=Group("Piece voice",transform).gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=.8f;voice.minDistance=.4f;voice.dopplerLevel=0;
            BuildTray();BuildGhosts();
            for(int h=0;h<2;h++)
            {
                hoverGlow[h]=Group("Piece hover "+(h==0?"left":"right"),transform);
                hoverColumn[h]=Part("Hover glow",PrimitiveType.Cylinder,hoverGlow[h],Vector3.zero,Vector3.one,new Color(1,.85f,.4f,.18f),veil).GetComponent<Renderer>();
                hoverRing[h]=Flat("Hover ring",hoverGlow[h],RingMesh(),veil).GetComponent<Renderer>();
                hoverGlow[h].gameObject.SetActive(false);
            }
            tip=new GameObject("Tower tip").AddComponent<EmberdeepTowerTip>();tip.transform.SetParent(transform,false);
        }

        // ---- Build ---------------------------------------------------------------------------------------------------
        static Transform Group(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        GameObject Part(string name,PrimitiveType type,Transform parent,Vector3 at,Vector3 scale,Color color,Material material=null)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=scale;
            var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);
            var r=go.GetComponent<Renderer>();r.sharedMaterial=material?material:clay;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            Tint(r,color);return go;
        }
        void Tint(Renderer r,Color color)
        {
            if(!r)return;block.Clear();
            if(r.sharedMaterial==veil)block.SetColor("_Color",color);else block.SetColor("_BaseColor",color);
            r.SetPropertyBlock(block);
        }
        Transform Flat(string name,Transform parent,Mesh mesh,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return go.transform;
        }
        Mesh RingMesh()
        {
            if(ringMesh)return ringMesh;
            const int segments=64;var v=new Vector3[segments*2+2];var t=new int[segments*6];
            for(int i=0;i<=segments;i++){float a=i*Mathf.PI*2/segments;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));v[i*2]=d;v[i*2+1]=d*.93f;}
            for(int i=0;i<segments;i++){int k=i*2;t[i*6]=k;t[i*6+1]=k+1;t[i*6+2]=k+2;t[i*6+3]=k+1;t[i*6+4]=k+3;t[i*6+5]=k+2;}
            ringMesh=new Mesh{name="Piece ring",vertices=v,triangles=t};ringMesh.RecalculateBounds();return ringMesh;
        }
        // A flat-top hexagon of corner radius 1 (scaled to the tile): filled, and its outline (width .1 of the radius).
        static Vector3 HexCornerAt(int k,float r){var o=EmberdeepBoardLayout.CornerOffset((HexCorner)k)/EmberdeepBoardLayout.HexRadius*r;return new Vector3(o.x,0,o.y);}
        Mesh HexFillMesh()
        {
            if(hexFillMesh)return hexFillMesh;
            var v=new Vector3[7];var t=new int[18];v[6]=Vector3.zero;
            for(int k=0;k<6;k++){v[k]=HexCornerAt(k,1);t[k*3]=6;t[k*3+1]=(k+1)%6;t[k*3+2]=k;}
            hexFillMesh=new Mesh{name="Ghost tile fill",vertices=v,triangles=t};hexFillMesh.RecalculateBounds();return hexFillMesh;
        }
        Mesh HexEdgeMesh()
        {
            if(hexEdgeMesh)return hexEdgeMesh;
            var v=new Vector3[12];var t=new int[36];
            for(int k=0;k<6;k++){v[k*2]=HexCornerAt(k,1);v[k*2+1]=HexCornerAt(k,.88f);}
            for(int k=0;k<6;k++)
            {
                int a=k*2,b=(k+1)%6*2,i=k*6;
                t[i]=a;t[i+1]=a+1;t[i+2]=b;t[i+3]=a+1;t[i+4]=b+1;t[i+5]=b; // clockwise from above, like the ring
            }
            hexEdgeMesh=new Mesh{name="Ghost tile edge",vertices=v,triangles=t};hexEdgeMesh.RecalculateBounds();return hexEdgeMesh;
        }
        void BuildTray()
        {
            tray=Group("Piece tray",transform);
            var wood=new Color(.50f,.32f,.17f);
            trayBoard=Part("Tray board",PrimitiveType.Cube,tray,new Vector3(0,-.02f,0),new Vector3(TrayWidth,.12f,TrayDepth),wood).transform;
            for(int s=0;s<2;s++)
            {
                trayEnds[s]=Part("Tray rim",PrimitiveType.Cube,tray,Vector3.zero,new Vector3(TrayRim,.12f,TrayDepth),wood*.85f).transform;
                traySides[s]=Part("Tray rim",PrimitiveType.Cube,tray,Vector3.zero,new Vector3(TrayWidth,.12f,TrayRim),wood*.85f).transform;
            }
            for(int slot=0;slot<MaxSlots;slot++)traySlots[slot]=Part("Tray slot",PrimitiveType.Cylinder,tray,Vector3.zero,new Vector3(.74f,.012f,.74f),new Color(.30f,.19f,.10f)).transform;
            FitTray(MaxSlots,1);
            tray.gameObject.SetActive(false);
        }
        readonly Transform[] trayEnds=new Transform[2],traySides=new Transform[2],traySlots=new Transform[MaxSlots];Transform trayBoard;
        int trayShown=-1;float traySide;
        // The tray's board, rims and slot discs sized to a row of `slots`.
        void FitTray(int slots,float freeSide)
        {
            slots=Mathf.Clamp(slots,1,MaxSlots);
            if(slots==trayShown && freeSide==traySide)return;
            trayShown=slots;traySide=freeSide;
            float width=slots*SlotPitch+TrayRim*2;
            trayBoard.localScale=new Vector3(width,.12f,TrayDepth);
            for(int s=0;s<2;s++)
            {
                float sign=s==0?-1:1;
                trayEnds[s].localPosition=new Vector3(sign*(width-TrayRim)*.5f,.07f,0);
                traySides[s].localPosition=new Vector3(0,.07f,sign*(TrayDepth-TrayRim)*.5f);traySides[s].localScale=new Vector3(width,.12f,TrayRim);
            }
            for(int i=0;i<MaxSlots;i++)
            {
                bool on=i<slots;if(traySlots[i].gameObject.activeSelf!=on)traySlots[i].gameObject.SetActive(on);
                if(on)traySlots[i].localPosition=SlotLocal(i,slots,freeSide)-Vector3.up*TrayLift+Vector3.up*.045f;
            }
        }
        public int TraySlotsShown=>trayShown;
        static readonly Color TowerSteel=new Color(.62f,.66f,.66f),TowerTank=new Color(.12f,.45f,.74f),TowerCap=new Color(.92f,.95f,.95f),TowerRotor=new Color(.98f,.78f,.32f);
        static readonly Color Charred=new Color(.10f,.08f,.07f);
        // Tower v2 (2026-12-04): the standing tower sits in its own group ("Tower standing", pivot at its foot) so the wind-up
        // shakes it and the collapse tips it over; the charred stump ("Tower stump") replaces it once it has fallen.
        Transform BuildTower(Transform parent,Material material,Color tank,List<Renderer> renderers=null)
        {
            var root=new GameObject("Piece tower").transform;root.SetParent(parent,false);
            var standingRoot=Group("Tower standing",root);
            var parts=new List<Renderer>();var colours=new List<Color>();
            void Keep(GameObject go,Color c){var r=go.GetComponent<Renderer>();parts.Add(r);colours.Add(c);renderers?.Add(r);}
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f+Mathf.PI*.25f;
                Keep(Part("Tower leg",PrimitiveType.Cube,standingRoot,new Vector3(Mathf.Cos(a)*.22f,.56f,Mathf.Sin(a)*.22f),new Vector3(.07f,1.12f,.07f),TowerSteel,material),TowerSteel);
            }
            var body=Part("Tower tank",PrimitiveType.Cylinder,standingRoot,new Vector3(0,1.32f,0),new Vector3(.7f,.3f,.7f),tank,material);
            Keep(body,tank);
            Keep(Part("Tower cap",PrimitiveType.Cylinder,standingRoot,new Vector3(0,1.66f,0),new Vector3(.76f,.05f,.76f),TowerCap,material),TowerCap);
            var rotor=Part("Tower sprinkler",PrimitiveType.Cube,standingRoot,new Vector3(0,1.75f,0),new Vector3(.82f,.05f,.08f),TowerRotor,material);
            Keep(rotor,TowerRotor);
            if(renderers==null)
            {
                tanks.Add(body.GetComponent<Renderer>());rotors.Add(rotor.transform);
                standing.Add(standingRoot);towerParts.Add(parts.ToArray());towerColours.Add(colours.ToArray());
                // The shower while it rains: one soft, see-through column over the whole rain radius.
                var rain=Part("Tower rain",PrimitiveType.Cylinder,root,new Vector3(0,.88f,0),Vector3.one,new Color(.6f,.85f,1,.15f),veil);
                rain.SetActive(false);rains.Add(rain.GetComponent<Renderer>());
                stumps.Add(BuildStump(root));
            }
            return root;
        }
        // Burnt down: a scorched disc, three charred leg stubs, the blackened tank on its side, the cap beside it and a glowing
        // ember. Low (~.75 tall) and dark against the moss: it reads as "a tower died here" from the seat. Seven parts, as
        // many draws as the standing tower it replaces (which is switched off).
        Transform BuildStump(Transform root)
        {
            var stump=Group("Tower stump",root);
            Part("Stump scorch",PrimitiveType.Cylinder,stump,new Vector3(0,.012f,0),new Vector3(1.0f,.012f,1.0f),new Color(.07f,.06f,.05f));
            float[] stubs={.30f,.18f,.24f};
            for(int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*.5f+Mathf.PI*.25f;
                var leg=Part("Stump leg",PrimitiveType.Cube,stump,new Vector3(Mathf.Cos(a)*.22f,stubs[i]*.5f,Mathf.Sin(a)*.22f),new Vector3(.09f,stubs[i],.09f),Charred);
                leg.transform.localRotation=Quaternion.Euler(i*7-10,0,12-i*8);
            }
            var tank=Part("Stump tank",PrimitiveType.Cylinder,stump,new Vector3(.32f,.34f,.12f),new Vector3(.68f,.3f,.68f),new Color(.14f,.12f,.11f));
            tank.transform.localRotation=Quaternion.Euler(10,28,86);
            var cap=Part("Stump cap",PrimitiveType.Cylinder,stump,new Vector3(-.34f,.06f,-.22f),new Vector3(.72f,.05f,.72f),new Color(.22f,.20f,.19f));
            cap.transform.localRotation=Quaternion.Euler(14,0,-9);
            var ember=Part("Stump ember",PrimitiveType.Cube,stump,new Vector3(-.06f,.06f,.04f),new Vector3(.16f,.09f,.12f),new Color(1,.45f,.1f));
            ember.transform.localRotation=Quaternion.Euler(0,35,0);
            stump.gameObject.SetActive(false);
            return stump;
        }
        void BuildGhosts()
        {
            ghostRoot=Group("Placement ghost",transform);
            ghostTower=BuildTower(ghostRoot,veil,Color.white,ghostRenderers);
            ghostRing=Flat("Ghost rain radius",ghostRoot,RingMesh(),veil);ghostRenderers.Add(ghostRing.GetComponent<Renderer>());
            // Tile centres (2026-12-05): the tile under the tower, filled faintly and outlined in the colour of what it would
            // face there (green-white / amber / red), red as well where no tower goes.
            ghostTile=Group("Ghost tile",ghostRoot);
            ghostTileFill=Flat("Ghost tile fill",ghostTile,HexFillMesh(),veil).GetComponent<Renderer>();ghostTileFill.transform.localPosition=Vector3.up*.02f;
            ghostTileEdge=Flat("Ghost tile edge",ghostTile,HexEdgeMesh(),veil).GetComponent<Renderer>();ghostTileEdge.transform.localPosition=Vector3.up*.03f;
            float r=EmberdeepBoardLayout.HexRadius*GhostTileInset;ghostTile.localScale=new Vector3(r,1,r);
            ghostRoot.gameObject.SetActive(false);
        }

        // Rebuilds the level's towers (BuildIncident). The tray and the ghost persist. A new tower stays hidden until the
        // first Render (item 17: a level built while the level select is open never shows its towers at the arena origin).
        public void Build(FireRun current)
        {
            run=current;
            foreach(var p in pieces)if(p){p.gameObject.SetActive(false);Destroy(p.gameObject);}
            if(piecesRoot){Destroy(piecesRoot.gameObject);}
            pieces.Clear();rotors.Clear();tanks.Clear();rains.Clear();pieceBounds.Clear();
            standing.Clear();stumps.Clear();towerParts.Clear();towerColours.Clear();fellAt.Clear();
            piecesRoot=Group("Pieces",transform);
            for(int i=0;i<run.Pieces.Length;i++)
            {
                var t=BuildTower(piecesRoot,clay,TowerTank);
                fellAt.Add(-1);
                t.name="Piece tower "+i;pieces.Add(t);pieceBounds.Add(MeasureLocal(t));
                t.gameObject.SetActive(false);
            }
            for(int h=0;h<2;h++){hoverGlow[h].gameObject.SetActive(false);shownHover[h]=-1;}
            ghostRoot.gameObject.SetActive(false);tray.gameObject.SetActive(false);
        }
        public void Bind(FireRun current)
        {
            if(run==current)return;
            Unbind();run=current;
            run.TowerRained+=OnTowerRained;run.TowerCreaked+=OnTowerCreaked;run.TowerFell+=OnTowerFell;
        }
        void Unbind()
        {
            if(run==null)return;run.TowerRained-=OnTowerRained;run.TowerCreaked-=OnTowerCreaked;run.TowerFell-=OnTowerFell;
        }
        public int TowerRains {get;private set;}
        public int TowerCreaks {get;private set;}
        public int TowerFalls {get;private set;}
        // Tower v2: placeholder sounds (an audio pass comes later). The creak as the wind-up starts, the crash as it falls.
        void OnTowerCreaked(int i)
        {
            TowerCreaks++;if(!voice || i<0 || i>=run.Pieces.Length || !run.Pieces[i].Placed)return;
            voice.transform.position=transform.TransformPoint(run.Spots[run.Pieces[i].Spot]+Vector3.up*1.3f);voice.PlayOneShot(CreakClip,.5f);
        }
        void OnTowerFell(int i)
        {
            TowerFalls++;if(!voice || i<0 || i>=run.Pieces.Length || !run.Pieces[i].Placed)return;
            voice.transform.position=transform.TransformPoint(run.Spots[run.Pieces[i].Spot]+Vector3.up*.6f);voice.PlayOneShot(CollapseClip,.6f);
        }
        void OnTowerRained(int i)
        {
            TowerRains++;if(!effects || i<0 || i>=run.Pieces.Length)return;
            var at=transform.TransformPoint(run.RainPoint(run.Pieces[i])+Vector3.up*1.2f);
            effects.Burst(at,run.TowerRadius*FireMiniature.Scale);voice.transform.position=at;voice.PlayOneShot(RainClip,.5f);
        }
        public void PlayPlace(Vector3 world){if(voice){voice.transform.position=world;voice.PlayOneShot(ThudClip,.5f);}}

        // ---- Per frame ---------------------------------------------------------------------------------------------
        // hidden (item 17): the level select or the shop is open; everything is switched off, whatever the phase.
        public void Render(FireRun current,Bounds board,Carry carry,Camera eye,float dt,bool hidden=false)
        {
            run=current;dt=Mathf.Clamp(dt,0,.1f);clock+=dt;
            bool live=!hidden && run.BoardRules && run.HasPieces && (run.Phase==FirePhase.Preparing || run.Phase==FirePhase.Fighting);
            float side=FreeSide;int slots=Slots(run);
            if(tray.gameObject.activeSelf!=live)tray.gameObject.SetActive(live);
            tray.localPosition=TrayCentre(board,PumpSideNow);FitTray(slots,side);
            for(int i=0;i<pieces.Count && i<run.Pieces.Length;i++)RenderPiece(i,run.Pieces[i],carry,side,slots,live,dt);
            RenderHover(carry,live);
            RenderGhost(carry,live);
        }
        void RenderPiece(int i,FireRun.Piece p,Carry carry,float side,int slots,bool live,float dt)
        {
            var t=pieces[i];bool held=carry.Id==i;
            bool show=live;
            if(t.gameObject.activeSelf!=show)t.gameObject.SetActive(show);if(!show)return;
            if(held){t.localPosition=carry.Local;t.localScale=Vector3.one;t.localRotation=Quaternion.identity;}
            else if(!p.Placed){t.localPosition=tray.localPosition+SlotLocal(PieceSlot(i),slots,side);t.localScale=Vector3.one*TrayScale;t.localRotation=Quaternion.identity;}
            else{t.localPosition=run.Spots[p.Spot];t.localScale=Vector3.one;t.localRotation=Quaternion.identity;}
            if(!held && carry.Hovered(i)){t.localScale*=HoverScale;t.localPosition+=Vector3.up*HoverLift;}
            RenderTowerBody(i,p,held);
            if(rotors[i])rotors[i].localRotation=Quaternion.Euler(0,p.Raining?clock*520:0,0);
            if(p.Raining && effects)effects.Sprinkler(transform.TransformPoint(run.Spots[p.Spot]+Vector3.up*1.75f),run.TowerRadius*FireMiniature.Scale,dt);
            var rain=rains[i];
            if(rain)
            {
                bool raining=p.Raining && p.Placed && !held;if(rain.gameObject.activeSelf!=raining)rain.gameObject.SetActive(raining);
                if(raining)
                {
                    // Fades in and out over the first and last half second of the 4 s shower.
                    float fade=Mathf.Clamp01((EmberdeepPieceTuning.TowerSeconds-p.RainRemaining)/.5f)*Mathf.Clamp01(p.RainRemaining/.5f);
                    rain.transform.localScale=new Vector3(run.TowerRadius*2,.88f,run.TowerRadius*2);
                    Tint(rain,new Color(.62f,.86f,1,(.10f+.05f*Mathf.Sin(clock*11))*fade));
                }
            }
        }
        // ---- Tower v2 (2026-12-04): wind-up shake, scorch, collapse, stump ----------------------------------------------
        public const float CollapseSeconds=.55f,ShakeDegrees=4,TrembleDegrees=1.2f;
        public bool StumpShown(int piece)=>piece>=0 && piece<stumps.Count && stumps[piece] && stumps[piece].gameObject.activeInHierarchy;
        public bool StandingShown(int piece)=>piece>=0 && piece<standing.Count && standing[piece] && standing[piece].gameObject.activeInHierarchy;
        // How far the standing tower leans right now (degrees): the wind-up shake, or the fall.
        public float TowerLean(int piece)=>StandingShown(piece)?Quaternion.Angle(Quaternion.identity,standing[piece].localRotation):0;
        void RenderTowerBody(int i,FireRun.Piece p,bool held)
        {
            var up=i<standing.Count?standing[i]:null;if(!up)return;
            bool fallen=p.Destroyed && p.Placed && !held;
            if(!fallen)fellAt[i]=-1;else if(fellAt[i]<0)fellAt[i]=clock;
            float tip=fallen?Mathf.Clamp01((clock-fellAt[i])/CollapseSeconds):0;
            bool down=fallen && tip>=1;
            if(up.gameObject.activeSelf==down)up.gameObject.SetActive(!down);
            var stump=stumps[i];
            if(stump && stump.gameObject.activeSelf!=down)
            {
                stump.gameObject.SetActive(down);
                // Dust and smoke as it hits the ground.
                if(down && effects)effects.Extinguish(transform.TransformPoint(run.Spots[p.Spot]+Vector3.up*.35f),.9f*FireMiniature.Scale,transform.up);
            }
            if(down)
            {
                // The ember in the wreck glows on (the last part).
                Tint(stump.GetChild(stump.childCount-1).GetComponent<Renderer>(),Color.Lerp(new Color(.55f,.12f,.03f),new Color(1,.55f,.15f),.5f+.5f*Mathf.Sin(clock*3.1f+i*1.7f)));
                return;
            }
            // Standing: it tips over sideways and sinks as it falls, shakes through the wind-up (harder toward the rain) and
            // trembles while fire burns next to it.
            if(fallen)
            {
                float e=tip*tip,side=(i&1)==0?1:-1;
                up.localRotation=Quaternion.Euler(0,0,side*82*e);up.localPosition=Vector3.down*.25f*e;
            }
            else if(p.Winding && p.Placed && !held)
            {
                float k=1-p.WindUpRemaining/EmberdeepPieceTuning.TowerWindUpSeconds,a=ShakeDegrees*(.4f+.6f*k);
                up.localRotation=Quaternion.Euler(a*Mathf.Sin(clock*53),0,a*Mathf.Sin(clock*41+1.3f));up.localPosition=Vector3.up*.02f*Mathf.Abs(Mathf.Sin(clock*67));
            }
            else if(p.Burners>0 && p.Placed && !held && run.Phase==FirePhase.Fighting)
            {up.localRotation=Quaternion.Euler(TrembleDegrees*Mathf.Sin(clock*31),0,TrembleDegrees*Mathf.Sin(clock*27+.7f));up.localPosition=Vector3.zero;}
            else{up.localRotation=Quaternion.identity;up.localPosition=Vector3.zero;}
            // The tank shows its state (full, building pressure, raining, empty); every part scorches toward charred as the
            // health goes.
            var parts=towerParts[i];var colours=towerColours[i];if(parts==null)return;
            float scorch=(1-Mathf.Clamp01(p.Health))*.8f;
            for(int k=0;k<parts.Length;k++)
            {
                var c=colours[k];
                if(parts[k]==tanks[i])
                    c=p.Raining?Color.Lerp(new Color(.25f,.65f,.95f),Color.white,.3f+.3f*Mathf.Sin(clock*14))
                        :p.Winding?Color.Lerp(TowerTank,new Color(.72f,.9f,1),.5f+.5f*Mathf.Sin(clock*24))
                        :p.Used?new Color(.30f,.38f,.42f):TowerTank;
                Tint(parts[k],Color.Lerp(c,Charred,scorch));
            }
        }
        // One soft gold column around the hovered piece's visible box and a ring at its foot, per hand (one when both hands
        // hover the same piece).
        void RenderHover(Carry carry,bool live)
        {
            float pulse=.5f+.5f*Mathf.Sin(clock*6);
            for(int h=0;h<2;h++)
            {
                int id=h==0?carry.Hover0:carry.Hover1;
                if(h==1 && id==carry.Hover0)id=-1;
                var root=Piece(id);
                bool show=live && id>=0 && id!=carry.Id && root && root.gameObject.activeInHierarchy;
                if(hoverGlow[h].gameObject.activeSelf!=show)hoverGlow[h].gameObject.SetActive(show);
                shownHover[h]=show?id:-1;if(!show)continue;
                var b=LocalBox(id);float s=root.localScale.x; // arena units: pieces are children of this view (no tilt between)
                float radius=Mathf.Max(b.extents.x,b.extents.z)*s;
                hoverGlow[h].localPosition=root.localPosition;hoverGlow[h].localRotation=root.localRotation;
                var column=hoverColumn[h].transform;
                column.localPosition=new Vector3(b.center.x*s,b.center.y*s,b.center.z*s);
                column.localScale=new Vector3(radius*2.5f,b.extents.y*s*1.12f,radius*2.5f);
                Tint(hoverColumn[h],new Color(1,.86f,.45f,.12f+.08f*pulse));
                var ring=hoverRing[h].transform;ring.localPosition=Vector3.up*(.03f-HoverLift);
                float r=radius*1.7f+.04f*pulse;ring.localScale=new Vector3(r,1,r);
                Tint(hoverRing[h],new Color(1,.8f,.3f,.55f+.35f*pulse));
            }
        }
        void RenderGhost(Carry carry,bool live)
        {
            int tile=carry.Spot>=0?run.SpotTile(carry.Spot):carry.Tile;
            bool show=live && carry.Id>=0 && tile>=0 && tile<run.Board.Tiles.Length;
            if(ghostRoot.gameObject.activeSelf!=show)ghostRoot.gameObject.SetActive(show);
            if(!show){GhostValid=false;RingRadius=0;GhostRisk=TowerRisk.Safe;return;}
            GhostValid=carry.Valid;
            var at=carry.Spot>=0?run.Spots[carry.Spot]:new Vector3(run.Board.Tiles[tile].Position.x,run.Board.Tiles[tile].Lift,run.Board.Tiles[tile].Position.z);
            ghostRoot.localPosition=at+Vector3.up*(EmberdeepHexTileView.Top+.01f);ghostRoot.localRotation=Quaternion.identity;
            // Owner's playtest round 3 (2026-12-05): three colours, by one rule. Red: it can't go here (no ghost ring).
            // Yellow: it goes here but fire is near (a neighbouring tile burns, or sits next to fire: TowerRisk Doomed /
            // AtRisk; the tower pin over it says how bad, EmberdeepTreeReadout). Green: it goes here and no fire is near.
            GhostRisk=carry.Valid?carry.Risk:TowerRisk.Safe;
            bool doomed=GhostRisk==TowerRisk.Doomed,near=GhostRisk!=TowerRisk.Safe;
            float pulse=.5f+.5f*Mathf.Sin(clock*(doomed?11:7));
            var color=!carry.Valid?new Color(1,.25f,.18f,.42f+.14f*pulse):near?new Color(1,.84f,.16f,.48f+.18f*pulse)
                :new Color(.36f,1,.46f,.42f+.14f*pulse);
            foreach(var r in ghostRenderers)Tint(r,color);
            RingRadius=carry.Spot>=0?run.TowerRadius:0;
            if(ghostRing.gameObject.activeSelf!=(RingRadius>0))ghostRing.gameObject.SetActive(RingRadius>0);
            // The rain ring lies flat over the highest field tile it covers (heights, 2026-12-05), not through it.
            float ringLift=RingRadius>0?Mathf.Max(0,run.Board.MaxLiftWithin(new Vector2(at.x,at.z),RingRadius,true)-at.y):0;
            ghostRing.localScale=new Vector3(RingRadius,1,RingRadius);ghostRing.localPosition=Vector3.up*(.03f+ringLift);
            Tint(ghostRing.GetComponent<Renderer>(),!carry.Valid?new Color(1,.3f,.2f,.5f):near?new Color(1,.88f,.4f,.5f+.15f*pulse)
                :new Color(.55f,.88f,1,.55f+.15f*pulse));
            var edge=!carry.Valid?new Color(1,.2f,.12f,.75f+.2f*pulse):near?new Color(1,.82f,.12f,.8f+.2f*pulse):new Color(.3f,1,.42f,.7f+.2f*pulse);
            Tint(ghostTileFill,new Color(edge.r,edge.g,edge.b,edge.a*.3f));Tint(ghostTileEdge,edge);
        }

        // ---- Audio, synthesized once -------------------------------------------------------------------------------
        static AudioClip thud,rain;
        static AudioClip ThudClip=>thud?thud:thud=Synth("Piece set down",.16f,t=>(Mathf.Sin(2*Mathf.PI*180*t)+.6f*Mathf.Sin(2*Mathf.PI*410*t))*Mathf.Exp(-t*32)*.6f*Mathf.Clamp01(t*600));
        static AudioClip RainClip
        {
            get
            {
                if(rain)return rain;var r=new System.Random(3);
                rain=Synth("Tower rain",1.6f,t=>{float n=(float)(r.NextDouble()*2-1);return n*.32f*Mathf.Clamp01(t*8)*Mathf.Exp(-t*1.4f);});return rain;
            }
        }
        // Tower v2 placeholders. Creak: a low strained groan with stick-slip ticks, the length of the wind-up.
        static AudioClip creak,collapse;
        static AudioClip CreakClip
        {
            get
            {
                if(creak)return creak;var r=new System.Random(11);float lp=0;
                creak=Synth("Tower creak",EmberdeepPieceTuning.TowerWindUpSeconds+.05f,t=>
                {
                    float phase=2*Mathf.PI*(78*t-14/(2*Mathf.PI*1.6f)*Mathf.Cos(2*Mathf.PI*1.6f*t));
                    float saw=2*Mathf.Repeat(phase/(2*Mathf.PI),1)-1;
                    float slip=Mathf.Pow(Mathf.Max(0,Mathf.Sin(2*Mathf.PI*19*t+2.5f*Mathf.Sin(2*Mathf.PI*2.7f*t))),10);
                    lp=Mathf.Lerp(lp,(float)(r.NextDouble()*2-1),.08f);
                    float env=Mathf.Clamp01(t/.06f)*Mathf.Clamp01((EmberdeepPieceTuning.TowerWindUpSeconds+.05f-t)/.12f);
                    return (saw*.28f*(.35f+.65f*slip)+lp*.9f*slip)*env;
                });
                return creak;
            }
        }
        // Collapse: a crash (noise burst over a low thump and a dull metal clang), then the tank hitting the ground.
        static AudioClip CollapseClip
        {
            get
            {
                if(collapse)return collapse;var r=new System.Random(5);float lp=0;
                collapse=Synth("Tower collapse",1.1f,t=>
                {
                    lp=Mathf.Lerp(lp,(float)(r.NextDouble()*2-1),.25f);
                    float crash=lp*.55f*Mathf.Exp(-t*5)*Mathf.Clamp01(t*300);
                    float thump=Mathf.Sin(2*Mathf.PI*52*t)*.5f*Mathf.Exp(-t*8);
                    float clang=(Mathf.Sin(2*Mathf.PI*410*t)+.7f*Mathf.Sin(2*Mathf.PI*637*t))*.08f*Mathf.Exp(-t*6);
                    float u=t-.42f,land=u>0?(Mathf.Sin(2*Mathf.PI*68*u)*.45f+lp*.3f)*Mathf.Exp(-u*11)*Mathf.Clamp01(u*400):0;
                    return Mathf.Clamp((crash+thump+clang+land)*Mathf.Clamp01((1.1f-t)/.1f),-.9f,.9f);
                });
                return collapse;
            }
        }
        static AudioClip Synth(string name,float seconds,System.Func<float,float> wave)
        {
            const int rate=22050;int n=Mathf.CeilToInt(seconds*rate);var data=new float[n];
            for(int i=0;i<n;i++)data[i]=wave(i/(float)rate);
            var clip=AudioClip.Create(name,n,1,rate,false);clip.SetData(data,0);return clip;
        }
        void OnDestroy(){Unbind();if(clay)Destroy(clay);if(veil)Destroy(veil);if(ringMesh)Destroy(ringMesh);if(hexFillMesh)Destroy(hexFillMesh);if(hexEdgeMesh)Destroy(hexEdgeMesh);}
    }
}
