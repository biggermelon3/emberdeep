using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // LoopSpec §4.6 readability. Presentation only: nothing here writes FireRun.
    //  - A camera-facing flame pin and heat bar above every burning canopy, all in one dynamic
    //    opaque mesh (one draw call, no per-tree objects), so back rows read past the front rows.
    //  - Owner 2026-12-03 (item 3): the same pin over every burning sheep, its bar = Animal.Health
    //    (it drains while the sheep burns; at 0 the sheep is lost). Same mesh and draw; it runs with the sheep.
    //  - Tower v2 (owner 2026-12-04): a damaged water tower's pin (a tower glyph, bar = its Health), a fallen one's grey
    //    cracked tower, and the red / amber warning pin over a carried tower's ghost. Same mesh and draw. Towers stand
    //    in the middle of a tile since ember-towers3 (2026-12-05): the pins stand over the tile's middle.
    //  - A clear "out" puff and hiss when a burning tree turns Saved.
    //  - Trees between the eye and the aim point dither out (alpha-clip variant of the surface
    //    shader, swapped in only while fading, so all other draws keep early-Z).
    // FireRescueGame keeps the tree tint (_Heat/_Wetness/_Scorch); this class adds only _Fade.
    public sealed class EmberdeepTreeReadout : MonoBehaviour
    {
        // Forest units (x FireMiniature.Scale = metres). *tune*
        public const float BarGap=.16f, BarWidth=.62f, BarHeight=.09f, Border=.028f, PinGap=.05f, PinHeight=.42f;
        // See-through fade. Headset test 2026-11-22: at .78 (22% of the pixels kept) and the full crown width (1.08) the
        // front rows went to lace over the passthrough. Now a fading tree keeps 75% of its pixels (the 4x4 dither clips 4
        // of 16), and only a tree whose inner crown (FadeMargin of its radius) sits on the eye-to-aim line fades. The aimed
        // tree stays solid within SolidMargin of its radius.
        public const float MaximumFade=.25f, FadeSeconds=.14f, FadeMargin=.6f, SolidMargin=1.08f;
        // A burning tree's underside fire-glow never drops below this, however low its heat.
        public const float MinimumHeatTint=.3f;
        // A burning sheep's bar stands BarGap over SheepTop (units over its ground point, the board's arena units): the tops
        // of its flame tongues (EmberdeepPalmAim.SheepTop). The camp's bigger sheep set their own (EmberdeepCampPlay).
        public float SheepTop=EmberdeepPalmAim.SheepTop;
        public const string FadeKeyword="EMBERDEEP_DITHER_FADE";
        // §4.4 forecast: a dashed ember ring floats just over the crown of the next tree to catch (and around
        // the next grass patch), so it reads past the front rows. Same mesh, same draw. *tune*
        public const int RingDashes=12;
        public const float RingLift=.10f, RingScale=.78f, RingWidth=.06f, RingSpin=28, GrassRingHeight=.30f, GrassRingRadius=.50f;
        // Grass sits in the gaps under the canopy, so its ring also sends a dashed stalk up to a small halo
        // above the crowns: the same "halo over the canopy" cue the trees get.
        public const float StalkTop=2.55f, StalkDash=.16f, StalkGap=.11f, HaloRadius=.24f;
        // Item 4 (2026-12-06): trees differ in height (EmberdeepTreeLook). What stands over "the crowns" stands over the
        // tallest crown within NearCrowns of it: the grass halo HaloOver above it (StalkTop at least), a tower's pin
        // TowerPinOver above it (TowerPinHeight over its tile at least: .5 over the 2026-12-05 tallest crowns).
        public const float NearCrowns=1.3f, HaloOver=.2f, TowerPinOver=.5f;
        const float Lift=.0006f; // metres: layers step toward the eye instead of z-fighting
        // Flame glyph, unit height, centred; first point is the fan centre.
        static readonly Vector2[] Flame={new Vector2(0,-.14f),new Vector2(0,.5f),new Vector2(.13f,.27f),new Vector2(.24f,.08f),new Vector2(.30f,-.12f),
            new Vector2(.28f,-.30f),new Vector2(.17f,-.45f),new Vector2(0,-.5f),new Vector2(-.17f,-.45f),new Vector2(-.28f,-.30f),
            new Vector2(-.30f,-.12f),new Vector2(-.24f,.08f),new Vector2(-.13f,.27f)};
        static readonly int FadeId=Shader.PropertyToID("_Fade");
        // Tower v2 (owner 2026-12-04, D3): a damaged tower carries a pin like the trees' (same mesh, same draw): its bar is
        // its Health (blue, flashing red under TowerLowHealth) under a small water-tower glyph instead of a flame (a drop
        // read as a flame), with a little flame at its feet while fire burns next to it. A fallen tower shows a grey,
        // cracked, leaning tower for FallenPinSeconds. A tower carried over a tile where it would burn down
        // (TowerRisk.Doomed) shows a red cracked leaning tower over the ghost, one at risk (AtRisk) an amber tower.
        // The pin stands at TowerPinHeight (arena units over the tile's middle), above the neighbouring trees' pins, on a thin
        // stalk down to TowerStalkBase (the tower's top), so it reads as the tower's.
        public const float TowerPinHeight=3.2f, TowerStalkBase=1.85f, FallenPinSeconds=2.5f, TowerLowHealth=.35f, TowerPinScale=1.45f;
        // The tower glyph, unit height (y -.5 to .5): rectangles (centre, half size) and leg segments (from, to, width).
        static readonly Vector4[] GlyphBoxes={new Vector4(0,.40f,.27f,.05f),new Vector4(0,.19f,.22f,.16f)}; // cap, tank
        static readonly Vector4[] GlyphLegs={new Vector4(-.14f,.04f,-.26f,-.48f),new Vector4(.14f,.04f,.26f,-.48f),new Vector4(-.2f,-.24f,.2f,-.24f)};
        // The crack across a broken tower's tank (unit height, left to right).
        static readonly Vector2[] Crack={new Vector2(-.22f,.27f),new Vector2(-.08f,.13f),new Vector2(.03f,.25f),new Vector2(.12f,.08f),new Vector2(.22f,.15f)};

        Transform[] roots=System.Array.Empty<Transform>();
        Renderer[][] parts=System.Array.Empty<Renderer[]>();
        Material[][][] originals=System.Array.Empty<Material[][]>(), clones=System.Array.Empty<Material[][]>();
        float[] tops=System.Array.Empty<float>(), lows=System.Array.Empty<float>(), radii=System.Array.Empty<float>(), fades=System.Array.Empty<float>();
        bool[] fading=System.Array.Empty<bool>();
        TreeState[] states=System.Array.Empty<TreeState>(), grassStates=System.Array.Empty<TreeState>();
        readonly Dictionary<Material,Material> fadeMaterials=new Dictionary<Material,Material>();
        readonly List<Vector3> vertices=new List<Vector3>(2048);
        readonly List<Color32> colors=new List<Color32>(2048);
        readonly List<int> indices=new List<int>(4096);
        Mesh mesh; MeshRenderer meshRenderer; Material material;
        AudioSource voice; AudioClip outClip;
        Color32 backing, track, outline, outer, core, hot, low, ringBack, ringHot, ringWarm, ringNext;
        Color32 dropWater, dropShine, barFull, barLow, crackDark, doomFill, warnFill, ashFill;
        // Tower pins (one per piece, -1 none), the fall times they track, and the carried tower's warning.
        float[] towerBars=System.Array.Empty<float>(), towerFell=System.Array.Empty<float>();
        bool previewOn; Vector3 previewCorner; TowerRisk previewRisk; int previewFrame=-10;
        public int TowerPins {get;private set;}
        // The bar drawn over tower piece i last tick (its Health), -1 when it has no bar.
        public float TowerBarOf(int piece)=>piece>=0 && piece<towerBars.Length?towerBars[piece]:-1;
        // The warning pin drawn over the carried tower last tick (Safe: none).
        public TowerRisk PreviewShown {get;private set;}
        // FireRescueGame.Pieces, every frame a tower is carried over a spot (its tile's middle, arena units). A warning (AtRisk,
        // Doomed) shows from the next readout tick; nothing set for a frame, nothing shown.
        public void SetTowerPreview(Vector3 corner,TowerRisk risk){previewOn=risk!=TowerRisk.Safe;previewCorner=corner;previewRisk=risk;previewFrame=Time.frameCount;}
        float lastTick=-1, outReadyAt;

        public int Markers {get;private set;}
        public int SheepPins {get;private set;}
        // The bar drawn over sheep i last tick (its Health, 0-1), -1 when it has no pin.
        public float SheepBarOf(int sheep)=>sheep>=0 && sheep<sheepBars.Length?sheepBars[sheep]:-1;
        float[] sheepBars=System.Array.Empty<float>();
        public int Faded {get;private set;}
        public int Outs {get;private set;}
        public int Rings {get;private set;}
        public int GrassOuts {get;private set;}
        // 0-1 forecast pulse, shared by the rings, the tree ember glow and the grass ember.
        public float Pulse {get;private set;}
        public int Count=>roots.Length;
        public float FadeOf(int tree)=>tree>=0 && tree<fades.Length?fades[tree]:0;
        // The spirit's spotlight (FireRescueGame.ApplySpotlight): only the towers' pins and the carried tower's warning, so a
        // tower carried into the fire during the tower lesson still warns (headset check 2026-12-06: the whole readout
        // stood down for the line, the warning with it).
        public bool TowersOnly {get;set;}
        public bool FadingMaterial(int tree)=>tree>=0 && tree<fading.Length && fading[tree];
        public float TopOf(int tree)=>tree>=0 && tree<tops.Length?tops[tree]:0;
        // The highest crown top (arena y) among the trees within reach of (x, z) on the board; -inf when none (item 4).
        public float CrownTopNear(Transform arena,float x,float z,float reach=NearCrowns)
        {
            float best=float.NegativeInfinity;if(!arena)return best;
            for(int i=0;i<roots.Length;i++)
            {
                if(!roots[i])continue;var c=arena.InverseTransformPoint(roots[i].position);float dx=c.x-x,dz=c.z-z;
                if(dx*dx+dz*dz<reach*reach)best=Mathf.Max(best,c.y+tops[i]*roots[i].lossyScale.y/arena.lossyScale.y);
            }
            return best;
        }
        // The arena y at target that something must stand over to be seen from eye above every crown near the sight line
        // (crown centres within lateral of it, between the eye and target): the line from the eye over each crown's top,
        // carried on to target. -inf when no crown is in the way (headset check 2026-12-06: the weathervane).
        public float SightClearAt(Transform arena,Vector3 eye,Vector3 target,float lateral)
        {
            float need=float.NegativeInfinity,span=target.z-eye.z;if(!arena || span<.5f || !float.IsFinite(eye.sqrMagnitude))return need;
            for(int i=0;i<roots.Length;i++)
            {
                if(!roots[i] || i>=tops.Length)continue;var c=arena.InverseTransformPoint(roots[i].position);
                float d=c.z-eye.z;if(d<.5f || c.z>=target.z)continue;
                if(Mathf.Abs(c.x-(eye.x+(target.x-eye.x)*d/span))>lateral)continue;
                float top=c.y+tops[i]*roots[i].lossyScale.y/arena.lossyScale.y;
                need=Mathf.Max(need,eye.y+(top-eye.y)*span/d);
            }
            return need;
        }
        // A tower pin's height (arena y) over a tile point (item 4): TowerPinHeight over it, or TowerPinOver above the
        // tallest crown near it.
        public float TowerPinY(Transform arena,Vector3 corner)=>Mathf.Max(corner.y+TowerPinHeight,CrownTopNear(arena,corner.x,corner.z)+TowerPinOver);

        void Awake()
        {
            var shader=Resources.Load<Shader>("EmberdeepTreeReadout");
            if(!shader)throw new System.InvalidOperationException("EmberdeepTreeReadout shader missing.");
            material=new Material(shader){name="Emberdeep tree readout"};
            mesh=new Mesh{name="Emberdeep burning tree markers"};mesh.MarkDynamic();
            var go=new GameObject("Burning tree markers");go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;meshRenderer=go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial=material;meshRenderer.shadowCastingMode=ShadowCastingMode.Off;meshRenderer.receiveShadows=false;
            meshRenderer.lightProbeUsage=LightProbeUsage.Off;meshRenderer.reflectionProbeUsage=ReflectionProbeUsage.Off;meshRenderer.enabled=false;
            backing=Tone(.07f,.045f,.035f);track=Tone(.30f,.12f,.05f);outline=Tone(.11f,.04f,.02f);
            outer=Tone(1,.40f,.06f);core=Tone(1,.86f,.36f);hot=Tone(1,.30f,.06f);low=Tone(1,.80f,.25f);
            ringBack=Tone(.10f,.04f,.02f);ringHot=Tone(1,.78f,.32f);ringWarm=Tone(1,.38f,.05f);ringNext=Tone(.82f,.26f,.04f);
            dropWater=Tone(.22f,.62f,1);dropShine=Tone(.80f,.94f,1);barFull=Tone(.30f,.72f,1);barLow=Tone(1,.30f,.14f);
            crackDark=Tone(.05f,.03f,.03f);doomFill=Tone(1,.22f,.12f);warnFill=Tone(1,.70f,.16f);ashFill=Tone(.42f,.40f,.39f);
            outClip=SynthesizeOut();
            var audio=new GameObject("Tree out hiss");audio.transform.SetParent(transform,false);
            voice=audio.AddComponent<AudioSource>();voice.playOnAwake=false;voice.loop=false;voice.clip=outClip;
            voice.spatialBlend=.75f;voice.rolloffMode=AudioRolloffMode.Linear;voice.minDistance=.5f;voice.maxDistance=8;
            voice.dopplerLevel=0;voice.priority=110;
        }
        static Color32 Tone(float r,float g,float b)
        {
            var c=new Color(r,g,b,1);
            return QualitySettings.activeColorSpace==ColorSpace.Linear?(Color32)c.linear:(Color32)c;
        }

        // Overrides one tree's measured top (root-local units: where its bar and pin stand), for a fire with no crown mesh
        // (the camp's campfire and sapling, EmberdeepCampPlay). Call after Build.
        public void SetTop(int tree,float top){if(tree>=0 && tree<tops.Length && float.IsFinite(top))tops[tree]=top;}
        // Item 4 (2026-12-06): a tree whose crown is known exactly (EmberdeepTreeLook.Volume, root-local arena units: crown
        // foot, top, radius) takes it instead of the measured one. The measure is a world box round the renderers, which a
        // tilted board skews (the default board is pitched 30 deg): pins, rings and the fade then sit on the actual crown.
        public void SetShape(int tree,float low,float top,float radius)
        {
            if(tree<0 || tree>=tops.Length || !float.IsFinite(low) || !float.IsFinite(top) || !float.IsFinite(radius))return;
            lows[tree]=low;tops[tree]=top;radii[tree]=radius;
        }
        // Called once per incident build. renderers[i] may be null (no fade, bounds from the root).
        public void Build(FireRun run,Transform[] treeRoots,Renderer[][] renderers)
        {
            int count=treeRoots?.Length??0;
            roots=new Transform[count];parts=new Renderer[count][];originals=new Material[count][][];clones=new Material[count][][];
            tops=new float[count];lows=new float[count];radii=new float[count];fades=new float[count];fading=new bool[count];states=new TreeState[count];
            for(int i=0;i<count;i++)
            {
                var root=treeRoots[i];roots[i]=root;if(!root)continue;
                var set=renderers!=null && i<renderers.Length && renderers[i]!=null?renderers[i]:root.GetComponentsInChildren<Renderer>();
                parts[i]=set;originals[i]=new Material[set.Length][];clones[i]=new Material[set.Length][];
                float unit=Mathf.Max(1e-5f,root.lossyScale.y);
                Bounds all=default,crown=default;bool any=false;float crownArea=-1;
                for(int r=0;r<set.Length;r++)
                {
                    if(!set[r])continue;originals[i][r]=set[r].sharedMaterials;
                    var b=set[r].bounds;if(!any){all=b;any=true;}else all.Encapsulate(b);
                    float area=b.extents.x*b.extents.z;if(area>crownArea){crownArea=area;crown=b;}
                }
                if(!any){tops[i]=2;lows[i]=.4f;radii[i]=.55f;}
                else
                {
                    tops[i]=root.InverseTransformPoint(new Vector3(all.center.x,all.max.y,all.center.z)).y;
                    lows[i]=root.InverseTransformPoint(new Vector3(crown.center.x,crown.min.y,crown.center.z)).y;
                    radii[i]=Mathf.Max(crown.extents.x,crown.extents.z)/unit;
                }
                states[i]=run!=null && i<run.Trees.Length?run.Trees[i].State:TreeState.Safe;
            }
            grassStates=new TreeState[run!=null?run.Grass.Length:0];
            for(int g=0;g<grassStates.Length;g++)grassStates[g]=run.Grass[g].State;
            Markers=Faded=Outs=Rings=GrassOuts=TowerPins=0;lastTick=-1;towerBars=towerFell=System.Array.Empty<float>();PreviewShown=TowerRisk.Safe;
            if(mesh)mesh.Clear(false);if(meshRenderer)meshRenderer.enabled=false;
        }

        public void Tick(FireRun run,Transform arena,Camera eye,FireRescueVfx effects,bool aiming,Vector3 aimWorld)
        {
            if(run==null || !arena || !mesh)return;
            float now=Time.unscaledTime,dt=lastTick<0?0:Mathf.Clamp(now-lastTick,0,.1f);lastTick=now;
            int count=Mathf.Min(roots.Length,run.Trees.Length);
            // Out moment: Heat reached 0 and the tree turned Saved. Saved trees never relight.
            int outs=0;Vector3 outAt=default;
            for(int i=0;i<count;i++)
            {
                var state=run.Trees[i].State;
                if(states[i]==TreeState.Burning && state==TreeState.Saved && roots[i])
                {
                    float unit=roots[i].lossyScale.y;
                    var crown=roots[i].position+arena.up*(tops[i]*.62f*unit);
                    if(effects)effects.Extinguish(crown,radii[i]*unit,arena.up);
                    outs++;outAt=crown;
                }
                states[i]=state;
            }
            // Grass goes out with a smaller puff at ground level.
            for(int g=0;g<grassStates.Length && g<run.Grass.Length;g++)
            {
                var state=run.Grass[g].State;
                if(grassStates[g]==TreeState.Burning && state==TreeState.Saved)
                {
                    var at=arena.TransformPoint(new Vector3(run.Grass[g].Position.x,run.Grass[g].Position.y-EmberdeepBoardTuning.GrassHeight+.2f,run.Grass[g].Position.z));
                    if(effects)effects.Extinguish(at,EmberdeepGrassView.Radius*arena.lossyScale.y,arena.up);
                    outs++;outAt=at;GrassOuts++;
                }
                grassStates[g]=state;
            }
            if(outs>0){Outs+=outs;PlayOut(outAt,outs,now);}
            Pulse=.5f+.5f*Mathf.Sin(now*Mathf.PI*2*PulseHz(run));
            // See-through: dither every tree whose crown cuts the eye-to-aim segment.
            Faded=0;
            bool sight=aiming && eye && float.IsFinite(aimWorld.sqrMagnitude);
            Vector3 e=sight?arena.InverseTransformPoint(eye.transform.position):default,a=sight?arena.InverseTransformPoint(aimWorld):default;
            for(int i=0;i<count;i++)
            {
                bool occludes=false;
                if(sight && roots[i])
                {
                    var c=arena.InverseTransformPoint(roots[i].position);
                    occludes=Occludes(e,a,c,radii[i]*FadeMargin,c.y+lows[i],c.y+tops[i],radii[i]*SolidMargin);
                }
                fades[i]=Mathf.MoveTowards(fades[i],occludes?MaximumFade:0,dt*MaximumFade/FadeSeconds);
                SetFading(i,fades[i]>.001f);
                if(fading[i])Faded++;
            }
            BuildMarkers(run,arena,eye,now,count);
        }

        // Eye e and aim a in arena space; the crown is a vertical cylinder of radius r from y0 to y1. A tree whose centre
        // is within solid (default r) of the aim point is the one aimed at and stays solid.
        public static bool Occludes(Vector3 e,Vector3 a,Vector3 c,float r,float y0,float y1,float solid=-1)
        {
            float ax=a.x-c.x,az=a.z-c.z;if(solid<0)solid=r;
            if(ax*ax+az*az<solid*solid)return false; // the tree being aimed at stays solid
            float dx=a.x-e.x,dz=a.z-e.z,dd=dx*dx+dz*dz;if(dd<1e-6f)return false;
            float fx=e.x-c.x,fz=e.z-c.z,fd=fx*dx+fz*dz,ff=fx*fx+fz*fz-r*r;
            float disc=fd*fd-dd*ff;if(disc<=0)return false;
            float root=Mathf.Sqrt(disc),t0=(-fd-root)/dd,t1=(-fd+root)/dd;
            if(t1<=0 || t0>=1)return false;
            t0=Mathf.Max(t0,0);t1=Mathf.Min(t1,1);
            float h0=e.y+(a.y-e.y)*t0,h1=e.y+(a.y-e.y)*t1;
            return Mathf.Min(h0,h1)<=y1 && Mathf.Max(h0,h1)>=y0;
        }

        void SetFading(int tree,bool on)
        {
            if(fading[tree]==on)return;
            fading[tree]=on;
            var set=parts[tree];if(set==null)return;
            for(int r=0;r<set.Length;r++)
            {
                var renderer=set[r];var source=originals[tree][r];if(!renderer || source==null)continue;
                if(!on){renderer.sharedMaterials=source;continue;}
                if(clones[tree][r]==null)
                {
                    var swapped=new Material[source.Length];
                    for(int m=0;m<source.Length;m++)swapped[m]=FadeMaterial(source[m]);
                    clones[tree][r]=swapped;
                }
                renderer.sharedMaterials=clones[tree][r];
            }
        }
        Material FadeMaterial(Material source)
        {
            if(!source)return source;
            if(fadeMaterials.TryGetValue(source,out var clone))return clone;
            var keyword=source.shader.keywordSpace.FindKeyword(FadeKeyword);
            if(!keyword.isValid || !source.HasProperty(FadeId)){fadeMaterials[source]=source;return source;}
            clone=new Material(source){name=source.name+" (dither fade)"};clone.EnableKeyword(keyword);
            fadeMaterials[source]=clone;return clone;
        }

        void BuildMarkers(FireRun run,Transform arena,Camera eye,float now,int count)
        {
            vertices.Clear();colors.Clear();indices.Clear();Markers=0;Rings=0;SheepPins=0;
            int flock=run.Animals?.Length??0;
            if(sheepBars.Length!=flock)sheepBars=new float[flock];
            for(int i=0;i<flock;i++)sheepBars[i]=-1;
            if(!eye){meshRenderer.enabled=false;return;}
            var view=eye.transform;
            var toLocal=meshRenderer.transform.worldToLocalMatrix;
            for(int i=0;i<count && !TowersOnly;i++)
            {
                var data=run.Trees[i];if(data.State!=TreeState.Burning || !roots[i])continue;
                float unit=roots[i].lossyScale.y;
                Pin(toLocal,view,roots[i].position+arena.up*((tops[i]+BarGap)*unit),unit,Mathf.Clamp01(data.Heat/100),now,i*1.7f);
                Markers++;
            }
            // Burning sheep: the same pin over its flames, its bar = Health. A sheep in a hand keeps its pin (it still burns).
            for(int i=0;i<flock && !TowersOnly;i++)
            {
                var a=run.Animals[i];if(a==null || !a.OnFire || a.State==AnimalState.Lost || !float.IsFinite(a.Position.sqrMagnitude))continue;
                float unit=arena.lossyScale.y,health=Mathf.Clamp01(a.Health);
                Pin(toLocal,view,arena.TransformPoint(a.Position)+arena.up*((SheepTop+BarGap)*unit),unit,health,now,i*2.3f+.9f);
                sheepBars[i]=health;SheepPins++;
            }
            BuildTowerPins(run,arena,toLocal,view,now);
            if(!TowersOnly)BuildRings(run,arena,now,count,view.right);
            if(Markers+SheepPins+TowerPins+Rings==0 && PreviewShown==TowerRisk.Safe){mesh.Clear(false);meshRenderer.enabled=false;return;}
            mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0,true);
            meshRenderer.enabled=true;
        }
        // Tower v2: the damaged towers' pins, the fallen ones' grey cracked drops, and the carried tower's warning.
        void BuildTowerPins(FireRun run,Transform arena,Matrix4x4 toLocal,Transform view,float now)
        {
            TowerPins=0;PreviewShown=TowerRisk.Safe;
            int n=run.Pieces?.Length??0;
            if(towerBars.Length!=n){towerBars=new float[n];towerFell=new float[n];for(int i=0;i<n;i++)towerFell[i]=-1;}
            float unit=arena.lossyScale.y;bool live=run.Phase==FirePhase.Preparing || run.Phase==FirePhase.Fighting; // not over the outcome
            for(int i=0;i<n;i++)
            {
                towerBars[i]=-1;var p=run.Pieces[i];
                if(p.Kind!=FirePieceKind.Tower || !p.Placed || !run.ValidSpot(p.Spot) || !live){towerFell[i]=-1;continue;}
                var corner=run.Spots[p.Spot];var anchor=arena.TransformPoint(new Vector3(corner.x,TowerPinY(arena,corner),corner.z));
                var basePoint=arena.TransformPoint(new Vector3(corner.x,corner.y+(p.Destroyed?.5f:TowerStalkBase),corner.z));
                if(p.Destroyed)
                {
                    if(towerFell[i]<0)towerFell[i]=now;
                    if(now-towerFell[i]>FallenPinSeconds)continue;
                    TowerPin(toLocal,view,basePoint,anchor,unit,-1,TowerGlyph.Fallen,false,now,i*1.3f);TowerPins++;continue;
                }
                towerFell[i]=-1;
                if(!p.Damaged)continue;
                float health=Mathf.Clamp01(p.Health);
                TowerPin(toLocal,view,basePoint,anchor,unit,health,TowerGlyph.Health,p.Burners>0 && run.Phase==FirePhase.Fighting,now,i*1.3f);
                towerBars[i]=health;TowerPins++;
            }
            if(previewOn && previewFrame>=Time.frameCount-1)
            {
                var anchor=arena.TransformPoint(new Vector3(previewCorner.x,TowerPinY(arena,previewCorner),previewCorner.z));
                var basePoint=arena.TransformPoint(new Vector3(previewCorner.x,previewCorner.y+TowerStalkBase,previewCorner.z));
                // Round 3 (2026-12-05): the carry preview is the yellow warning tower for any fire near it, so nothing red
                // shows over a tile the tower can go on (red = can't place, EmberdeepPieceView.RenderGhost).
                TowerPin(toLocal,view,basePoint,anchor,unit,-1,TowerGlyph.Warning,false,now,.4f);
                PreviewShown=previewRisk;
            }
        }
        // One camera-facing bar (fill 0-1: a tree's heat, a sheep's health) with the flame pin over it, standing on anchor
        // (world). unit: metres per arena unit there.
        void Pin(Matrix4x4 toLocal,Transform view,Vector3 anchor,float unit,float fill,float now,float phase)
        {
            Vector3 right=view.right,up=view.up,toward=-view.forward;
            // Mild size compensation so the back row's pins are not half the front row's.
            float s=unit*Mathf.Clamp(Vector3.Distance(view.position,anchor)/.85f,.9f,1.35f);
            var bar=anchor+up*((BarHeight*.5f+Border)*s);
            Quad(toLocal,bar,right,up,(BarWidth*.5f+Border)*s,(BarHeight*.5f+Border)*s,backing);
            Quad(toLocal,bar+toward*Lift,right,up,BarWidth*.5f*s,BarHeight*.5f*s,track);
            if(fill>0)
            {
                float half=BarWidth*.5f*fill*s;
                Quad(toLocal,bar-right*(BarWidth*.5f*s-half)+toward*(Lift*2),right,up,half,BarHeight*.5f*s,Color32.Lerp(low,hot,fill));
            }
            float pin=PinHeight*s*(1+.08f*Mathf.Sin(now*9.5f+phase));
            var centre=anchor+up*((BarHeight+Border*2+PinGap+PinHeight*.5f)*s);
            Fan(toLocal,centre,right,up,pin*1.18f,outline);
            Fan(toLocal,centre+toward*Lift,right,up,pin,outer);
            Fan(toLocal,centre+toward*(Lift*2)-up*(pin*.13f),right,up,pin*.5f,core);
        }
        // The pulse quickens as the next catch draws near (Plan phase: the first seconds after Start).
        static float PulseHz(FireRun run)
        {
            float eta=run.ForecastSeconds(0);
            return eta<0?1.2f:Mathf.Lerp(3.2f,1.1f,Mathf.Clamp01(eta/8));
        }
        void BuildRings(FireRun run,Transform arena,float now,int count,Vector3 viewRight)
        {
            Rings=0;
            var toLocal=meshRenderer.transform.worldToLocalMatrix;
            Vector3 x=arena.right,z=arena.forward,up=arena.up;
            for(int slot=0;slot<EmberdeepBoardTuning.ForecastSlots;slot++)
            {
                int cell=run.ForecastCell(slot);if(cell<0)continue;
                Vector3 centre;float radius,stalk=StalkTop;
                if(cell<run.Trees.Length)
                {
                    if(cell>=count || !roots[cell])continue;
                    float unit=roots[cell].lossyScale.y;
                    centre=roots[cell].position+up*((tops[cell]+RingLift)*unit);radius=Mathf.Max(.34f,radii[cell]*RingScale)*unit;
                }
                else
                {
                    int g=cell-run.Trees.Length;if(g>=run.Grass.Length)continue;
                    var p=run.Grass[g].Position;centre=arena.TransformPoint(new Vector3(p.x,p.y-EmberdeepBoardTuning.GrassHeight+GrassRingHeight,p.z));radius=GrassRingRadius*arena.lossyScale.y;
                    stalk=Mathf.Max(StalkTop,CrownTopNear(arena,p.x,p.z)-(p.y-EmberdeepBoardTuning.GrassHeight)+HaloOver); // over the crowns round it (item 4)
                }
                float width=RingWidth*arena.lossyScale.y*(slot==0?1:.8f);
                var dash=slot==0?Color32.Lerp(ringWarm,ringHot,Pulse):Color32.Lerp(ringNext,ringWarm,Pulse*.6f);
                float spin=now*RingSpin*(slot==0?1:-.7f)*Mathf.Deg2Rad;
                if(cell>=run.Trees.Length)
                {
                    float scale=arena.lossyScale.y,top=(stalk-GrassRingHeight)*scale,period=(StalkDash+StalkGap)*scale;
                    var side=Vector3.ProjectOnPlane(viewRight,up).normalized*(width*.5f);
                    // Dashes climb the stalk, like sparks rising toward the halo.
                    for(float y=Mathf.Repeat(now*.35f*scale,period)+RingWidth*scale;y<top;y+=period)
                    {
                        float y1=Mathf.Min(top,y+StalkDash*scale);
                        Strip(toLocal,centre+up*y,centre+up*y1,side*1.7f,0,ringBack);
                        Strip(toLocal,centre+up*y,centre+up*y1,side,-1,dash);
                    }
                    var halo=centre+up*top;float haloRadius=HaloRadius*scale;
                    for(int d=0;d<RingDashes/2;d++)
                    {
                        float a0=spin+d*Mathf.PI*4/RingDashes,a1=a0+Mathf.PI*4/RingDashes*.56f;
                        Arc(toLocal,halo,x,z,up,haloRadius,width*1.7f,a0-.05f,a1+.05f,0,ringBack);
                        Arc(toLocal,halo,x,z,up,haloRadius,width,a0,a1,Lift*1.5f,dash);
                    }
                }
                for(int d=0;d<RingDashes;d++)
                {
                    float a0=spin+d*Mathf.PI*2/RingDashes,a1=a0+Mathf.PI*2/RingDashes*.56f;
                    Arc(toLocal,centre,x,z,up,radius,width*1.7f,a0-.03f,a1+.03f,0,ringBack);
                    Arc(toLocal,centre,x,z,up,radius,width,a0,a1,Lift*1.5f,dash);
                }
                Rings++;
            }
        }
        // A vertical band from a to b, widened along side; toward < 0 steps it a hair toward the viewer.
        void Strip(Matrix4x4 toLocal,Vector3 a,Vector3 b,Vector3 side,float toward,Color32 color)
        {
            int first=vertices.Count;var lift=toward<0?Vector3.Cross((b-a).normalized,side.normalized)*(Lift*2):Vector3.zero; // up x right = toward the eye
            vertices.Add(toLocal.MultiplyPoint3x4(a-side+lift));vertices.Add(toLocal.MultiplyPoint3x4(a+side+lift));
            vertices.Add(toLocal.MultiplyPoint3x4(b+side+lift));vertices.Add(toLocal.MultiplyPoint3x4(b-side+lift));
            for(int k=0;k<4;k++)colors.Add(color);
            indices.Add(first);indices.Add(first+2);indices.Add(first+1);
            indices.Add(first);indices.Add(first+3);indices.Add(first+2);
        }
        // A flat arc band in the board plane (the readout shader draws both faces).
        void Arc(Matrix4x4 toLocal,Vector3 centre,Vector3 x,Vector3 z,Vector3 up,float radius,float width,float a0,float a1,float lift,Color32 color)
        {
            const int steps=3;int first=vertices.Count;
            for(int k=0;k<=steps;k++)
            {
                float a=Mathf.Lerp(a0,a1,k/(float)steps);var radial=x*Mathf.Cos(a)+z*Mathf.Sin(a);
                vertices.Add(toLocal.MultiplyPoint3x4(centre+up*lift+radial*(radius-width*.5f)));
                vertices.Add(toLocal.MultiplyPoint3x4(centre+up*lift+radial*(radius+width*.5f)));
                colors.Add(color);colors.Add(color);
            }
            for(int k=0;k<steps;k++)
            {
                int p=first+k*2;
                indices.Add(p);indices.Add(p+1);indices.Add(p+3);
                indices.Add(p);indices.Add(p+3);indices.Add(p+2);
            }
        }
        void Quad(Matrix4x4 toLocal,Vector3 centre,Vector3 right,Vector3 up,float halfWidth,float halfHeight,Color32 color)
        {
            int first=vertices.Count;
            vertices.Add(toLocal.MultiplyPoint3x4(centre-right*halfWidth-up*halfHeight));
            vertices.Add(toLocal.MultiplyPoint3x4(centre+right*halfWidth-up*halfHeight));
            vertices.Add(toLocal.MultiplyPoint3x4(centre+right*halfWidth+up*halfHeight));
            vertices.Add(toLocal.MultiplyPoint3x4(centre-right*halfWidth+up*halfHeight));
            for(int k=0;k<4;k++)colors.Add(color);
            indices.Add(first);indices.Add(first+2);indices.Add(first+1);
            indices.Add(first);indices.Add(first+3);indices.Add(first+2);
        }
        void Fan(Matrix4x4 toLocal,Vector3 centre,Vector3 right,Vector3 up,float height,Color32 color)=>Fan(toLocal,centre,right,up,height,color,Flame);
        void Fan(Matrix4x4 toLocal,Vector3 centre,Vector3 right,Vector3 up,float height,Color32 color,Vector2[] shape)
        {
            int first=vertices.Count;
            for(int k=0;k<shape.Length;k++){vertices.Add(toLocal.MultiplyPoint3x4(centre+(right*shape[k].x+up*shape[k].y)*height));colors.Add(color);}
            for(int k=1;k<shape.Length;k++){indices.Add(first);indices.Add(first+(k==shape.Length-1?1:k+1));indices.Add(first+k);}
        }
        // A flat band from a to b in the view plane (the crack in a broken drop).
        void Segment(Matrix4x4 toLocal,Vector3 a,Vector3 b,Vector3 toward,float width,Color32 color)
        {
            var side=Vector3.Cross(b-a,toward).normalized*(width*.5f);int first=vertices.Count;
            vertices.Add(toLocal.MultiplyPoint3x4(a-side));vertices.Add(toLocal.MultiplyPoint3x4(a+side));
            vertices.Add(toLocal.MultiplyPoint3x4(b+side));vertices.Add(toLocal.MultiplyPoint3x4(b-side));
            for(int k=0;k<4;k++)colors.Add(color);
            indices.Add(first);indices.Add(first+2);indices.Add(first+1);
            indices.Add(first);indices.Add(first+3);indices.Add(first+2);
        }
        enum TowerGlyph { Health, Warning, Doomed, Fallen }
        // A tower's pin: base (world) is the tower's top, anchor (world) where the pin stands; the stalk runs between. The
        // bar (fill 0-1 = Health; < 0 none) and the tower glyph over it. burning: a small flame at the glyph's feet. Sizes
        // and size compensation as the trees' Pin, the glyph a little larger (TowerPinScale).
        void TowerPin(Matrix4x4 toLocal,Transform view,Vector3 basePoint,Vector3 anchor,float unit,float fill,TowerGlyph glyph,bool burning,float now,float phase)
        {
            Vector3 right=view.right,up=view.up,toward=-view.forward;
            float s=unit*Mathf.Clamp(Vector3.Distance(view.position,anchor)/.85f,.9f,1.35f);
            Color32 fillColor=glyph==TowerGlyph.Doomed?doomFill:glyph==TowerGlyph.Warning?warnFill:glyph==TowerGlyph.Fallen?ashFill:dropWater;
            // The stalk: a thin line from the tower's top up to the pin.
            Segment(toLocal,basePoint,anchor,toward,.035f*s,outline);
            Segment(toLocal,basePoint+toward*Lift,anchor+toward*Lift,toward,.016f*s,glyph==TowerGlyph.Health?dropShine:fillColor);
            float barTop=0;
            if(fill>=0)
            {
                var bar=anchor+up*((BarHeight*.5f+Border)*s);
                Quad(toLocal,bar,right,up,(BarWidth*.5f+Border)*s,(BarHeight*.5f+Border)*s,backing);
                Quad(toLocal,bar+toward*Lift,right,up,BarWidth*.5f*s,BarHeight*.5f*s,track);
                if(fill>0)
                {
                    float half=BarWidth*.5f*fill*s;
                    var color=fill<TowerLowHealth?Color32.Lerp(barLow,barFull,.5f+.5f*Mathf.Sin(now*12)):barFull;
                    Quad(toLocal,bar-right*(BarWidth*.5f*s-half)+toward*(Lift*2),right,up,half,BarHeight*.5f*s,color);
                }
                barTop=BarHeight+Border*2+PinGap;
            }
            // A warning throbs; a broken tower leans; the fallen one leans further and sits still.
            float throb=glyph==TowerGlyph.Doomed?.12f*Mathf.Sin(now*11+phase):glyph==TowerGlyph.Warning?.07f*Mathf.Sin(now*7+phase):.03f*Mathf.Sin(now*5+phase);
            if(glyph==TowerGlyph.Fallen)throb=0;
            float size=PinHeight*TowerPinScale*s*(1+throb);
            var centre=anchor+up*((barTop+PinHeight*TowerPinScale*.5f)*s);
            float lean=(glyph==TowerGlyph.Doomed?-14:glyph==TowerGlyph.Fallen?-28:0)*Mathf.Deg2Rad;
            var gr=right*Mathf.Cos(lean)+up*Mathf.Sin(lean);var gu=up*Mathf.Cos(lean)-right*Mathf.Sin(lean);
            Glyph(toLocal,centre,gr,gu,toward,size,.05f,outline,0);
            Glyph(toLocal,centre,gr,gu,toward,size,0,fillColor,1);
            // The cap reads lighter.
            var cap=GlyphBoxes[0];Quad(toLocal,centre+(gr*cap.x+gu*cap.y)*size+toward*(Lift*2),gr,gu,cap.z*size*.9f,cap.w*size*.7f,glyph==TowerGlyph.Health?dropShine:Color32.Lerp(fillColor,dropShine,.45f));
            if(glyph==TowerGlyph.Doomed || glyph==TowerGlyph.Fallen)
                for(int k=0;k+1<Crack.Length;k++)
                    Segment(toLocal,centre+toward*(Lift*3)+(gr*Crack[k].x+gu*Crack[k].y)*size,centre+toward*(Lift*3)+(gr*Crack[k+1].x+gu*Crack[k+1].y)*size,toward,.06f*size,crackDark);
            if(burning || glyph==TowerGlyph.Doomed)
            {
                // Fire at its feet: a small flame licking the tower's legs.
                var flame=centre+(right*.42f-up*.28f)*size+toward*(Lift*4);float f=size*.4f*(1+.1f*Mathf.Sin(now*9.5f+phase));
                Fan(toLocal,flame,right,up,f*1.18f,outline);
                Fan(toLocal,flame+toward*Lift,right,up,f,outer);
                Fan(toLocal,flame+toward*(Lift*2)-up*(f*.13f),right,up,f*.5f,core);
            }
        }
        // The tower glyph's boxes and legs, grown by pad (unit heights), layer steps toward the eye.
        void Glyph(Matrix4x4 toLocal,Vector3 centre,Vector3 right,Vector3 up,Vector3 toward,float size,float pad,Color32 color,int layer)
        {
            var lift=toward*(Lift*layer);
            foreach(var g in GlyphBoxes)Quad(toLocal,centre+(right*g.x+up*g.y)*size+lift,right,up,(g.z+pad)*size,(g.w+pad)*size,color);
            foreach(var g in GlyphLegs)
            {
                var a=centre+(right*g.x+up*g.y)*size+lift;var c=centre+(right*g.z+up*g.w)*size+lift;var d=(c-a).normalized*(pad*size);
                Segment(toLocal,a-d,c+d,toward,(.1f+pad*2)*size,color);
            }
        }
        void PlayOut(Vector3 at,int trees,float now)
        {
            if(!voice || now<outReadyAt)return;
            outReadyAt=now+.07f;
            voice.transform.position=at;voice.Stop();
            voice.volume=Mathf.Min(.32f,.22f+.03f*(trees-1));voice.pitch=Random.Range(.94f,1.06f);voice.Play();
        }
        // "Pfff-tssh": a soft low puff under a steam hiss that tails off. Synthesized once.
        static AudioClip SynthesizeOut()
        {
            const int rate=22050;const float duration=.6f;
            int count=Mathf.CeilToInt(duration*rate);var samples=new float[count];
            uint random=48271u;float lowpass=0,body=0,phase=0;
            for(int i=0;i<count;i++)
            {
                float t=i/(float)rate,u=t/duration;
                random=random*1664525u+1013904223u;
                float noise=((random>>8)/16777215f)*2-1;
                lowpass=Mathf.Lerp(lowpass,noise,.10f);body=Mathf.Lerp(body,noise,.035f);
                float hiss=(noise-lowpass)*.30f*Mathf.Exp(-u*4.2f)*Mathf.Clamp01(t/.03f);
                float puff=body*2.2f*Mathf.Exp(-t*13);
                phase+=2*Mathf.PI*Mathf.Lerp(120,58,Mathf.Clamp01(t/.09f))/rate;
                float thump=Mathf.Sin(phase)*.28f*Mathf.Exp(-t*32);
                float edge=Mathf.Min(Mathf.Clamp01(t/.004f),Mathf.Clamp01((duration-t)/.02f));
                samples[i]=Mathf.Clamp((hiss+puff+thump)*edge,-.8f,.8f);
            }
            var clip=AudioClip.Create("Emberdeep tree out",count,1,rate,false);clip.SetData(samples,0);return clip;
        }

        void OnDestroy()
        {
            foreach(var pair in fadeMaterials)if(pair.Value && pair.Value!=pair.Key)Destroy(pair.Value);
            fadeMaterials.Clear();
            if(mesh)Destroy(mesh);if(material)Destroy(material);if(outClip)Destroy(outClip);
        }
    }
}
