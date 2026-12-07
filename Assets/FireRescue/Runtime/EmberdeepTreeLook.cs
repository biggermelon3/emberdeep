using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Item 4 (owner 2026-12-06: "more different variations and different heights"). One look per field tree, chosen from its
    // level and tile, so the same level always looks the same: FireRun lays the looks out with the field
    // (FireRun.TreeLooks), and the fireground (FireRescueGame.BuildIncident), the level gym preview and the level bot all read
    // them there. Made only from the art kit's two trees (Cedar, Broadleaf): proportions (crown width and height, a crown
    // raised on a longer trunk, trunk girth), a crown tint (the crown materials' own pigment shifted, through the
    // MaterialPropertyBlock the tree already carries, one per crown material) and an overall scale. No new meshes or
    // materials: a tree is still its three draws (two crown materials, the bark).
    //  - Variant: each tile hashes its own order of the variants; a tree takes the first one no neighbour (hex neighbours,
    //    1.15 apart) already has, with a height at least MinStep from every neighbour's where one fits (7 variants, at most 6
    //    neighbours, so a different variant always fits).
    //  - Height: Top (the crown's top over the tree's ground, arena units) = the variant's shape x its scale (hashed within
    //    the variant's range), .75-1.35 x the typical tree of 2026-12-05 (TypicalTop: the old
    //    Cedar/Broadleaf mix at 1-1.24). Height = Top / TypicalTop (FireRun.Tree.Height: the splash column and the flames).
    //  - Sight line: no crown (on its tile's lift) rises over the line from the default seat's eye across CanopyTop at the
    //    deepest row (EmberdeepRimHud: the readout strip, and the level select and shop, stand over that line), so the tall
    //    ones stand tall in the front and middle rows and are cut down toward the back.
    //  - Cabins in view: a tree between the seat and a cabin prefers a look under the line to the cabin's health bar, else is
    //    cut down to it (CabinCeiling).
    //  - The pause token on the plinth's front corner keeps clear of every tree's box, flat and tilted (ClearOfToken).
    //    Ranking: the token clear, a look no neighbour has, a cabin left in view, a height apart.
    // Everything that reads a tree's height takes the built tree's crown (EmberdeepTreeReadout pins, rings and fade via
    // SetShape, EmberdeepPalmAim bodies measured in the arena) or scales by Height (FireRun.ColumnPoint, FireRescueVfx
    // flames, EmberdeepEnvironmentVfx updrafts, the celebration sparks); the level bot, with no views, takes Volume (the
    // same numbers the views measure; EmberdeepPalmAim.Unmeasured). Handoff: .agents/local/notes/emberdeep-handoffs/
    // TREES-variety-heights.md.
    public static class EmberdeepTreeLook
    {
        public enum Species { Cedar, Broadleaf }
        // The kit models' meshes (EDV2_Cedar, EDV2_Broadleaf, model units = arena units at scale 1): the crown's and the trunk's
        // bounds. EmberdeepTreeLookTests.KitShapesMatchTheArt checks them against the art.
        public struct Kit { public string Id; public Vector3 CrownMin, CrownMax, TrunkMin, TrunkMax; public float TrunkTop=>TrunkMax.y; }
        public static readonly Kit[] Kits={
            new Kit{Id="Cedar",CrownMin=new Vector3(-.541f,.392f,-.585f),CrownMax=new Vector3(.600f,2.177f,.585f),TrunkMin=new Vector3(-.239f,0,-.256f),TrunkMax=new Vector3(.239f,1.843f,.256f)},
            new Kit{Id="Broadleaf",CrownMin=new Vector3(-.619f,1.014f,-.550f),CrownMax=new Vector3(.559f,1.956f,.560f),TrunkMin=new Vector3(-.298f,0,-.280f),TrunkMax=new Vector3(.298f,1.611f,.279f)}};
        // A variant: its model, an overall scale range, the crown's width (x z) and height (y, from its foot) over the model's,
        // the crown raised this far (arena units at scale 1) with the trunk stretched to follow (negative: lowered, shorter
        // trunk), the trunk's girth, and the crown pigment's tint (x the crown materials' _BaseColor). *tune*
        public struct Variant { public string Name; public Species Species; public float ScaleMin,ScaleMax,CrownWidth,CrownHeight,Raise,TrunkWidth; public Color Tint; }
        public static readonly Variant[] Variants={
            new Variant{Name="tall pine",Species=Species.Cedar,ScaleMin=1.04f,ScaleMax=1.13f,CrownWidth=.80f,CrownHeight=1.22f,Raise=.22f,TrunkWidth=.85f,Tint=new Color(.86f,.95f,1.02f)},
            new Variant{Name="cedar",Species=Species.Cedar,ScaleMin=1.02f,ScaleMax=1.14f,CrownWidth=1,CrownHeight=1,Raise=0,TrunkWidth=1,Tint=Color.white},
            new Variant{Name="young fir",Species=Species.Cedar,ScaleMin=.88f,ScaleMax=.94f,CrownWidth=.88f,CrownHeight=.90f,Raise=0,TrunkWidth=.8f,Tint=new Color(1.08f,1.08f,.92f)},
            new Variant{Name="round broadleaf",Species=Species.Broadleaf,ScaleMin=1.06f,ScaleMax=1.16f,CrownWidth=1.08f,CrownHeight=1.05f,Raise=-.15f,TrunkWidth=1,Tint=Color.white},
            new Variant{Name="old oak",Species=Species.Broadleaf,ScaleMin=1.18f,ScaleMax=1.28f,CrownWidth=1.2f,CrownHeight=1.12f,Raise=0,TrunkWidth=1.2f,Tint=new Color(.85f,.92f,.84f)},
            new Variant{Name="poplar",Species=Species.Broadleaf,ScaleMin=1.0f,ScaleMax=1.08f,CrownWidth=.72f,CrownHeight=1.75f,Raise=0,TrunkWidth=.8f,Tint=new Color(1.07f,1.05f,.84f)},
            new Variant{Name="bushy fir",Species=Species.Cedar,ScaleMin=.96f,ScaleMax=1.02f,CrownWidth=1.15f,CrownHeight=.90f,Raise=-.10f,TrunkWidth=.9f,Tint=new Color(.94f,.97f,.86f)}};
        // Gameplay (2026-12-06): broadleaf crowns sit ~1 unit up, so a palm arc dropping to the board passes under them more
        // often than under a cedar's (fewer pass-through waterings, LoopSpec §3.2). With 4 of 7 looks on the Broadleaf and
        // raised crowns, the bot's pars rose on 3 levels; 4 Cedar-based looks and no raised broadleaf crowns keep every
        // level's measured par as with the 2026-12-05 trees except SHEEPFOLD (one poplar beside the bot's arc) and WINDY
        // RIDGE (5 s faster). Numbers: .agents/local/notes/emberdeep-handoffs/TREES-variety-heights.md.
        // The 2026-12-05 trees, for Off: the kit's Cedar and Broadleaf as they come (variants Variants.Length + 0 / 1).
        static readonly Variant[] Plain={
            new Variant{Name="plain cedar",Species=Species.Cedar,ScaleMin=1,ScaleMax=1,CrownWidth=1,CrownHeight=1,Raise=0,TrunkWidth=1,Tint=Color.white},
            new Variant{Name="plain broadleaf",Species=Species.Broadleaf,ScaleMin=1,ScaleMax=1,CrownWidth=1,CrownHeight=1,Raise=0,TrunkWidth=1,Tint=Color.white}};
        public static Variant KindOf(int variant)=>variant<Variants.Length?Variants[variant]:Plain[variant-Variants.Length];
        // Tests and captures (A/B, like EmberdeepHexTileView.DecorOff): the 2026-12-05 trees (Cedar, Broadleaf every third,
        // at 1 + (i % 4) x .08, turned i x 137.5), Height 1 (the old splash column and flames). Read when a run lays out its
        // field. Env EMBERDEEP_TREES_OFF=1 (set in the editor process) starts it on, so a Play-mode capture survives its reload.
        public static bool Off=System.Environment.GetEnvironmentVariable("EMBERDEEP_TREES_OFF")=="1";
        // The 2026-12-05 average tree's crown top (arena units over its ground: the Cedar/Broadleaf mix at 1-1.24 measured
        // over 91 views, EmberdeepPalmAim.Typical then) and the height range around it.
        public const float TypicalTop=2.35f;
        public const float MinHeight=.75f,MaxHeight=1.35f;
        // Neighbours: trees closer than NeighbourReach (hex neighbours 1.15, the next ring 1.99). A neighbour's crown top
        // differs by at least MinStep where a variant allows. TintJitter: +- brightness per tree. *tune*
        public const float NeighbourReach=1.3f,MinStep=.15f,TintJitter=.05f;

        public struct Look
        {
            public int Variant;
            public float Scale, Yaw, Top, Height;   // overall scale, degrees, crown top (arena units over its ground), Top / TypicalTop
            public Color Tint;                       // x the crown materials' pigment
            public Variant Kind=>KindOf(Variant);
            public string Model=>Kits[(int)KindOf(Variant).Species].Id;
        }
        // A tree with no laid-out look (a run built without StartStage): the cedar at the typical height.
        public static Look Typical=>new Look{Variant=1,Scale=TypicalTop/ShapeTop(1),Top=TypicalTop,Height=1,Tint=Color.white};

        // The variant's crown top at scale 1 (arena units over its ground).
        public static float ShapeTop(int variant)
        {
            var v=KindOf(variant);var kit=Kits[(int)v.Species];
            return kit.CrownMin.y+v.Raise+(kit.CrownMax.y-kit.CrownMin.y)*v.CrownHeight;
        }
        // The highest a crown (plus the lift under it) may stand at board depth z: the sight line from the default seat's eye
        // over CanopyTop at EmberdeepRimHud.SightRowZ (arena units over the board top).
        // Follow-up 2026-12-06 (EmberdeepSeatedViewPlayTests skyline): by the tree's own distance from the eye, not its depth
        // alone (a tree off to the side stands nearer the horizon), and from both the flat board's eye and the tilted default
        // board's (TiltedSeatEye), the lower of the two.
        public static float SightTop(Vector3 p)
        {
            float top=float.PositiveInfinity;
            for(int t=0;t<2;t++)
            {
                var eye=t==0?SeatEye:TiltedSeatEye;float run=EmberdeepRimHud.SightRowZ-eye.z;if(run<=.5f)continue;
                float d=new Vector2(p.x-eye.x,p.z-eye.z).magnitude;
                top=Mathf.Min(top,eye.y-(eye.y-EmberdeepRimHud.CanopyTop)*d/run);
            }
            return top;
        }
        // The default seat's eye in the frame of the board pitched TiltDegrees toward the player about the front row's centre
        // on the board top (FireMiniature.PlaceCompact: the pivot stays put): higher and nearer than over the flat board.
        public static Vector3 TiltedSeatEye{get{var pivot=new Vector3(0,0,EmberdeepBoardLayout.FrontRowZ);return pivot+Tilt(SeatEye-pivot,-EmberdeepBoardLayout.TiltDegrees);}}
        // The default seat's eye over the flat board (arena units; EmberdeepGymPreview.SeatEye). The default board is pitched
        // toward the player, which only steepens the view: the lines below hold there too.
        public static Vector3 SeatEye=>new Vector3(0,(EmberdeepBoardLayout.EyeDrop-EmberdeepPlayArea.DefaultHeight)/FireMiniature.Scale,
            EmberdeepBoardLayout.FrontRowZ-(EmberdeepBoardLayout.EyeToFrontRow+EmberdeepPlayArea.DefaultDistance)/FireMiniature.Scale);
        // Cabins stay in view (HAYFIELD 2026-12-06: an old oak hid its cabin from the seat). A tree standing between the seat
        // and a cabin (its crown overlapping the cabin's roof as the seat sees it: within r + CabinHalf x s of the
        // eye-to-cabin line from above, s the tree's share of the way) prefers a look whose crown
        // stays under the line from the eye to the cabin's health bar (FireDiorama.CabinBarY over its ground); failing
        // that, it is cut down to it (never under MinHeight). CabinHalf: the .7 cabin's roof half width.
        public const float CabinHalf=.5f;
        public static float CabinTop=>FireDiorama.CabinBarY;
        // The highest a crown of radius r at p (a .7 point) may reach, arena y, so it hides none of the cabins (their ground
        // points); +inf when it stands in front of none.
        public static float CabinCeiling(Vector3 p,float r,IReadOnlyList<Vector3> cabins)
        {
            float ceiling=float.PositiveInfinity;if(cabins==null)return ceiling;
            var eye=SeatEye;
            foreach(var c in cabins)
            {
                float dx=c.x-eye.x,dz=c.z-eye.z,len2=dx*dx+dz*dz;if(len2<1e-6f)continue;
                float tx=p.x-eye.x,tz=p.z-eye.z,s=(tx*dx+tz*dz)/len2;
                if(s<=0 || s>=1)continue;                                       // not between the seat and the cabin
                float lateral=Mathf.Abs(dx*tz-dz*tx)/Mathf.Sqrt(len2);
                if(lateral>=r+CabinHalf*s)continue;                             // the cabin's width, seen from the eye, at the tree
                ceiling=Mathf.Min(ceiling,eye.y+(c.y+CabinTop-eye.y)*s);
            }
            return ceiling;
        }

        public static Look[] For(string key,FireRun.Tree[] trees,IReadOnlyList<Vector3> cabins=null)
        {
            var at=new Vector3[trees?.Length??0];for(int i=0;i<at.Length;i++)at[i]=trees[i].Position;
            return For(key,at,cabins);
        }
        // key: the level's Id. points: the trees' .7 points (FireRun.Tree.Position: on their tile's lift), in field order.
        // cabins: the cabins' ground points (on their lift), or null.
        public static Look[] For(string key,IReadOnlyList<Vector3> points,IReadOnlyList<Vector3> cabins=null)
        {
            int n=points?.Count??0;var looks=new Look[n];if(n==0)return looks;
            if(Off)
            {
                for(int i=0;i<n;i++)
                {
                    int plain=Variants.Length+(i%3==1?1:0);float s=1+(i%4)*.08f;
                    looks[i]=new Look{Variant=plain,Scale=s,Yaw=i*137.5f,Top=ShapeTop(plain)*s,Height=1,Tint=Color.white};
                }
                return looks;
            }
            uint level=Hash(key??"");var order=new int[Variants.Length];
            for(int i=0;i<n;i++)
            {
                var p=points[i];
                uint tile=Mix(Mix(level,(uint)Mathf.RoundToInt(p.x*100)),(uint)Mathf.RoundToInt(p.z*100));
                for(int k=0;k<order.Length;k++)order[k]=k;
                for(int k=order.Length-1;k>0;k--){int j=(int)(Mix(tile,(uint)(31+k))%(uint)(k+1));(order[k],order[j])=(order[j],order[k]);}
                float lift=p.y-FireRun.TrunkColumn,ceiling=SightTop(p)-lift;
                int bestScore=-1;Look best=default;int pinned=PinnedAt(key,p);
                foreach(int v in pinned>=0?new[]{pinned}:order)
                {
                    var look=Make(v,tile,ceiling);
                    // Cabins in view: under the line to the cabin as it grows, else cut down to it (the look's own crown width).
                    float cabin=CabinCeiling(p,Volume(look).CrownRadius,cabins)-lift;bool clear=look.Top<=cabin+1e-4f;
                    if(!clear)look=Make(v,tile,Mathf.Min(ceiling,cabin));
                    // The pause token: a tree whose boxes meet it is scaled down until they don't (never under MinHeight).
                    bool token=ClearOfToken(p,look);
                    if(!token)
                    {
                        var floor=Make(v,tile,0); // ceiling 0: the MinHeight floor
                        if(ClearOfToken(p,floor))
                        {
                            float lo=floor.Scale,hi=look.Scale;
                            for(int step=0;step<12;step++){float mid=(lo+hi)*.5f;if(ClearOfToken(p,Rescale(look,mid)))lo=mid;else hi=mid;}
                            look=Rescale(look,lo);token=true;
                        }
                        else look=floor;
                    }
                    bool distinct=true,apart=true;
                    for(int j=0;j<i;j++)
                    {
                        float dx=points[j].x-p.x,dz=points[j].z-p.z;if(dx*dx+dz*dz>=NeighbourReach*NeighbourReach)continue;
                        if(looks[j].Variant==v)distinct=false;
                        if(Mathf.Abs(looks[j].Top-look.Top)<MinStep)apart=false;
                    }
                    // The token kept clear first, then a different look than the neighbours, a cabin left in view, a height apart.
                    int score=(token?8:0)+(distinct?4:0)+(clear?2:0)+(apart?1:0);
                    if(score>bestScore){bestScore=score;best=look;}
                    if(score==15)break;
                }
                looks[i]=best;
            }
            return looks;
        }
        // Hand pins: a level's tree that always grows one look (the sight, cabin and token rules still size it). Set when a
        // look changes how the level plays (EmberdeepLevelBot.MeasurePar), so the par keeps the level's challenge.
        public struct Pin { public string Id; public float X,Z; public int Variant; }
        // FERN SLOPE (2026-12-06 par re-measure): a poplar (or tall pine) beside the arc to the burning oak behind it stays
        // dry and catches (bot 26.5 -> 37.7 s, par 45 -> 75); any lower crown is soaked on the way (par 50). Round broadleaf
        // also differs from both neighbours (young fir, old oak) in look and height. STONE FORD: a mid-left poplar did the same
        // (nine players' median 27.5 -> 36.4 s, so the river lesson fell to 1.19x); a cedar there gives par 45 and 1.57x. (The
        // front-corner poplar stays: only its narrow crown clears the pause token there.) A poplar's crown starts high and
        // narrow, so the arc passes under it.
        public static readonly List<Pin> Pins=new()
        {
            new Pin{Id="sheepfold",X=1.49f,Z=4.73f,Variant=3},  // round broadleaf
            new Pin{Id="stone-ford",X=-2.49f,Z=4.73f,Variant=1}, // cedar
        };
        static int PinnedAt(string key,Vector3 p)
        {
            foreach(var pin in Pins)if(pin.Id==key && Mathf.Abs(pin.X-p.x)<.1f && Mathf.Abs(pin.Z-p.z)<.1f && pin.Variant>=0 && pin.Variant<Variants.Length)return pin.Variant;
            return -1;
        }
        static Look Make(int variant,uint tile,float ceiling)
        {
            var v=Variants[variant];float shape=ShapeTop(variant);
            float scale=Mathf.Lerp(v.ScaleMin,v.ScaleMax,U(tile,101+(uint)variant));
            float lowest=MinHeight*TypicalTop/shape,highest=Mathf.Min(MaxHeight*TypicalTop,ceiling)/shape;
            scale=Mathf.Max(lowest,Mathf.Min(scale,highest)); // the sight line cuts a tall one down, never under MinHeight
            float bright=1+(U(tile,202)*2-1)*TintJitter;
            var tint=new Color(v.Tint.r*bright,v.Tint.g*bright,v.Tint.b*bright,1);
            float top=shape*scale;
            return new Look{Variant=variant,Scale=scale,Yaw=U(tile,303)*360,Top=top,Height=top/TypicalTop,Tint=tint};
        }
        static Look Rescale(Look look,float scale)
        {
            look.Scale=scale;look.Top=ShapeTop(look.Variant)*scale;look.Height=look.Top/TypicalTop;return look;
        }

        // The pause token (follow-up 2026-12-06, coordinator: EmberdeepHeadsetTest2PlayTests.PauseTokenSitsOnThePlinthWithoutClipping).
        // EmberdeepRimHud stands it on the plinth's top at the water-hand front corner (either corner: the hands swap). No tree's
        // trunk or crown box, as a renderer's bounds, flat or on the default board pitched TiltDegrees toward the player (a box
        // leans toward the seat by its height x sin 30, ~1 unit for a tall trunk), meets the token's box: TokenRadius round
        // (+-TokenX, TokenY, TokenZ), arena units (the coin's half width .28 + the test's .06 expand + margin). The kit
        // meshes are unreadable at runtime, so the test meets boxes; this keeps the boxes apart.
        public static readonly float TokenX=EmberdeepRimHud.TokenAcross*EmberdeepRimHud.DefaultBoard.extents.x;
        public static readonly float TokenZ=EmberdeepBoardLayout.CompactFront+EmberdeepRimHud.TokenIn/FireMiniature.Scale;
        public const float TokenY=.2f,TokenRadius=.45f;
        public static bool ClearOfToken(Vector3 p,Look look)
        {
            var root=new Vector3(p.x,p.y-FireRun.TrunkColumn,p.z);
            for(int side=-1;side<=1;side+=2)
            {
                var c=new Vector3(side*TokenX,TokenY,TokenZ);float dx=p.x-c.x,dz=p.z-c.z;
                if(dx*dx+dz*dz>16)continue; // no tree reaches 4 units out, tilted or not
                for(int t=0;t<2;t++)
                {
                    float tilt=t==0?0:EmberdeepBoardLayout.TiltDegrees;
                    var token=new Bounds(Tilt(c,tilt),Vector3.one*(TokenRadius*2));
                    if(PartBox(root,look,true,tilt).Intersects(token) || PartBox(root,look,false,tilt).Intersects(token))return false;
                }
            }
            return true;
        }
        // A part's box (the crown or the trunk) as a renderer's bounds show it, in the board's frame pitched tiltDegrees toward
        // the player: the kit mesh's bounds corners through the part (Apply), the look's turn and scale, the tree's root (its
        // ground point, arena units) and the pitch. A uniform scale and a move (the arena's own) leave whether boxes meet as is.
        public static Bounds PartBox(Vector3 root,Look look,bool crown,float tiltDegrees)
        {
            var v=look.Kind;var kit=Kits[(int)v.Species];var turn=Quaternion.Euler(0,look.Yaw,0);
            Vector3 lo=crown?kit.CrownMin:kit.TrunkMin,hi=crown?kit.CrownMax:kit.TrunkMax;
            var scale=crown?new Vector3(v.CrownWidth,v.CrownHeight,v.CrownWidth):new Vector3(v.TrunkWidth,(kit.TrunkTop+v.Raise)/kit.TrunkTop,v.TrunkWidth);
            var offset=crown?new Vector3(0,kit.CrownMin.y*(1-v.CrownHeight)+v.Raise,0):Vector3.zero;
            var box=default(Bounds);
            for(int c=0;c<8;c++)
            {
                var corner=new Vector3((c&1)==0?lo.x:hi.x,(c&2)==0?lo.y:hi.y,(c&4)==0?lo.z:hi.z);
                var q=Tilt(root+turn*(Vector3.Scale(corner,scale)+offset)*look.Scale,tiltDegrees);
                if(c==0)box=new Bounds(q,Vector3.zero);else box.Encapsulate(q);
            }
            return box;
        }
        // The board pitched toward the player by tiltDegrees about x (the back rises, an upright leans toward the seat), as the
        // arena's Quaternion.Euler(-tiltDegrees, 0, 0): y' = y cos + z sin, z' = z cos - y sin.
        public static Vector3 Tilt(Vector3 p,float tiltDegrees)
        {
            float a=tiltDegrees*Mathf.Deg2Rad,cs=Mathf.Cos(a),sn=Mathf.Sin(a);
            return new Vector3(p.x,p.y*cs+p.z*sn,p.z*cs-p.y*sn);
        }

        // ---- The view --------------------------------------------------------------------------------------------------
        // Shapes a kit tree (EmberdeepArtLibrary.Create(look.Model, ...): children "Canopy*" and "Trunk*") into the look.
        public static void Apply(Transform model,Look look)
        {
            if(!model)return;
            var v=look.Kind;var kit=Kits[(int)v.Species];
            model.localScale=Vector3.one*look.Scale;model.localRotation=Quaternion.Euler(0,look.Yaw,0);
            foreach(Transform part in model)
            {
                if(part.name.StartsWith("Canopy",StringComparison.Ordinal))
                {
                    part.localScale=new Vector3(v.CrownWidth,v.CrownHeight,v.CrownWidth);
                    part.localPosition=new Vector3(0,kit.CrownMin.y*(1-v.CrownHeight)+v.Raise,0); // scaled from its foot, then raised
                }
                else if(part.name.StartsWith("Trunk",StringComparison.Ordinal))
                    part.localScale=new Vector3(v.TrunkWidth,(kit.TrunkTop+v.Raise)/kit.TrunkTop,v.TrunkWidth);
            }
        }
        public static Renderer Crown(Transform model)
        {
            if(!model)return null;
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))if(r.name.StartsWith("Canopy",StringComparison.Ordinal))return r;
            return null;
        }
        // The crown's pigment per material slot: each crown material's own _BaseColor x the look's tint.
        public static Color[] CrownColors(Renderer crown,Look look)
        {
            if(!crown)return Array.Empty<Color>();
            var materials=crown.sharedMaterials;var colors=new Color[materials.Length];
            for(int m=0;m<materials.Length;m++)
            {
                var c=materials[m] && materials[m].HasProperty(BaseColorId)?materials[m].GetColor(BaseColorId):Color.white;
                colors[m]=new Color(c.r*look.Tint.r,c.g*look.Tint.g,c.b*look.Tint.b,c.a);
            }
            return colors;
        }
        // Puts the tree's state block (heat, wetness, scorch, fade, ember: FireRescueGame.RefreshTrees) on the crown with its
        // pigment, one block per crown material. block keeps the last pigment set: Clear it before reusing it elsewhere.
        public static void TintCrown(Renderer crown,MaterialPropertyBlock block,Color[] colors)
        {
            if(!crown || colors==null)return;
            for(int m=0;m<colors.Length;m++){block.SetColor(BaseColorId,colors[m]);crown.SetPropertyBlock(block,m);}
        }
        public static readonly int BaseColorId=Shader.PropertyToID("_BaseColor");

        // The crown as EmberdeepPalmAim.Build measures the built tree (its crown's mesh bounds turned into the arena, the
        // box round them): for the level bot and anything else with no views.
        public static EmberdeepPalmAim.Volume Volume(Look look)
        {
            var v=look.Kind;var kit=Kits[(int)v.Species];var turn=Quaternion.Euler(0,look.Yaw,0);
            float raise=kit.CrownMin.y*(1-v.CrownHeight)+v.Raise;
            var min=Vector3.one*float.MaxValue;var max=-min;
            for(int c=0;c<8;c++)
            {
                var corner=new Vector3((c&1)==0?kit.CrownMin.x:kit.CrownMax.x,(c&2)==0?kit.CrownMin.y:kit.CrownMax.y,(c&4)==0?kit.CrownMin.z:kit.CrownMax.z);
                var p=turn*new Vector3(corner.x*v.CrownWidth,corner.y*v.CrownHeight+raise,corner.z*v.CrownWidth)*look.Scale;
                min=Vector3.Min(min,p);max=Vector3.Max(max,p);
            }
            return new EmberdeepPalmAim.Volume{CrownLow=Mathf.Max(0,min.y),Top=max.y,CrownRadius=Mathf.Max(max.x-min.x,max.z-min.z)*.5f};
        }

        // ---- Hash ------------------------------------------------------------------------------------------------------
        static uint Hash(string s){uint h=2166136261;foreach(char c in s){h^=c;h*=16777619;}return h;}
        static uint Mix(uint h,uint v)
        {
            h^=v+0x9E3779B9u+(h<<6)+(h>>2);
            h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;return h;
        }
        static float U(uint seed,uint salt)=>(Mix(seed,salt)&0xFFFFFF)/16777216f;
    }
}
