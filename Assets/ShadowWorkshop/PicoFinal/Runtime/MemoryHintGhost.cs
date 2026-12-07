using System;
using CloudGarden.ShadowPuzzle;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShapeOfMemory
{
    // The third hint (2026-12-06, after the official playtest: "nudge first, full solution on request"): a see-through gold
    // copy of the pile drawn over the real one at an answer, so the player sees which way the pile must turn and turns it
    // until it sinks into its ghost. The pile is one rigid body turned through the orb, so one ghost is the whole answer.
    // - Its pose is the level's design pose (Torch2Projection.Solution): where the lock glides every find to, and the one
    //   whose shadow is the picture upright and the right way round. It never moves. (Until 2026-12-06 it showed the answer
    //   nearest the pile, which on an any-turn chapter is the picture turned to the pile's turn and can be a flipped
    //   answer; the user, after a headset test: turned into, it cast the picture "off rotate", sometimes unlike the
    //   picture, and the lock then had to turn it the rest of the way.)
    // - Drawn where the pile is drawn: its centre (Torch2Workshop.Position), each piece where Torch2World draws it (gathered:
    //   Torch2Workshop.Drawn) and at the pile's drawn scale (MemoryGame.PileScale times the pause's fold), so it folds away
    //   with the orb and opens out again with it.
    // - Only drawn: no colliders (the hands' rays, the gaze and the desktop's clicks find only colliders; the rings' reach is
    //   Torch2Input's own geometry), no shadows cast or taken (the walls' shadows are Torch2Projection's, cast from the
    //   level's pieces, which the ghost isn't one of), unlit, no depth written (the rings and hands drawn after it show
    //   through it), and hidden where a real piece stands in front of it (Shaders/PileGhost.shader): the pile turning into it
    //   reads as sinking in. One material for every piece; nothing allocated per frame.
    // - It fades out as the pile sinks into it (Fade of the angle between them: gone inside the level's lockAngle, whole
    //   from FadeOut times it), where the warming light and the lock take over. A find at another answer (a turned or
    //   flipped picture) leaves it whole, showing where the lock will turn the pile, and it fades out over AppearSeconds
    //   as that lock begins. It is gone at once once the memory is found, and whenever the host's Allowed says no
    //   (MemoryGame: only while playing, and folding for a pause).
    public sealed class MemoryHintGhost : MonoBehaviour
    {
        // The hint stage that shows it (MemoryGame.HintStage; MemoryProgress.MaxHints).
        public const int Stage=3;
        // Shaders/PileGhost.shader's material (Resources, so builds carry it).
        public const string MaterialPath="ShapeOfMemory/Pile ghost";
        // Degrees: gone within near of an answer (the level's lockAngle; NearDefault where it has none), whole from
        // FadeOut times near. It comes up (and fades with the angle) over AppearSeconds.
        public const float NearDefault=10,FadeOut=2.5f,AppearSeconds=.35f;
        // Its alpha at its fullest (the outline's; the middle shows the material's _Fill of it). .6 read too faint on the
        // lamp-lit page (captures, 2026-12-06).
        public const float Opacity=.75f;
        public Torch2Workshop Game{get;private set;}
        // The pose it shows: the design pose (a rotation in the level's own space, as Torch2Workshop.Rotation).
        public Quaternion Answer{get;private set;}
        // How much it shows now (0 gone .. 1), and the angle it is gone within.
        public float Shown{get;private set;}
        public float Near{get;private set;}
        // The host's say (null: always allowed).
        public Func<bool> Allowed;
        public int Count=>renderers.Length;
        // Whether its pieces are drawn at all this frame.
        public bool Drawn=>body&&body.gameObject.activeSelf;
        Transform body;
        Renderer[] renderers=Array.Empty<Renderer>();
        Material material;
        Color colour;
        float applied=-1;
        static readonly int BaseColor=Shader.PropertyToID("_BaseColor");

        // source: the ghost's material (MaterialPath; a host without it passes any see-through one), copied once for this
        // ghost, since its alpha fades. colour: its colour and full alpha.
        public static MemoryHintGhost Add(Torch2Workshop game,Material source,Color colour,Func<bool> allowed)
        {
            var root=new GameObject("Hint ghost");root.layer=game.world.Pile.gameObject.layer;root.transform.SetParent(game.transform,false);
            var ghost=root.AddComponent<MemoryHintGhost>();ghost.Build(game,source,colour,allowed);return ghost;
        }
        void Build(Torch2Workshop game,Material source,Color colour,Func<bool> allowed)
        {
            Game=game;Allowed=allowed;this.colour=colour;
            material=new Material(source){name="Hint ghost"};material.SetColor(BaseColor,MemoryPalette.Alpha(colour,0));
            body=new GameObject("Pieces").transform;body.gameObject.layer=gameObject.layer;body.SetParent(transform,false);
            var pieces=game.level.pieces;var list=new Renderer[pieces.Length];int n=0;
            foreach(var piece in pieces)
            {
                if(!piece.mesh)continue;
                var go=new GameObject(piece.label,typeof(MeshFilter),typeof(MeshRenderer));go.layer=gameObject.layer;go.transform.SetParent(body,false);
                // As Torch2World.Build places the real piece in the pile.
                go.transform.localPosition=game.Drawn(piece);go.transform.localRotation=Quaternion.Euler(piece.euler);go.transform.localScale=piece.Scale;
                go.GetComponent<MeshFilter>().sharedMesh=piece.mesh;
                var r=go.GetComponent<MeshRenderer>();var materials=new Material[Mathf.Max(1,piece.mesh.subMeshCount)];
                for(int m=0;m<materials.Length;m++)materials[m]=material;
                r.sharedMaterials=materials;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                list[n++]=r;
            }
            Array.Resize(ref list,n);renderers=list;
            Near=NearOf(game.level);
            Answer=Quaternion.Normalize(game.Projection.Solution);transform.localRotation=Answer;
            Debug.Log($"SHAPE_OF_MEMORY_HINT_GHOST {game.level.name} design pose, {Quaternion.Angle(game.Rotation,Answer):0} degrees from the pile ({game.Projection.AngleToAnswer(game.Rotation):0} from its nearest answer), {renderers.Length} pieces");
            body.gameObject.SetActive(false);Shown=0;Follow();
        }
        // The angle a level's ghost is gone within: its lockAngle (no lock further out), else NearDefault.
        public static float NearOf(Torch2Level level)=>level.lockAngle>0?level.lockAngle:NearDefault;
        // How much the ghost shows for a pile angle degrees from it (0 within near, 1 from FadeOut*near).
        public static float Fade(float angle,float near)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(near,near*FadeOut,angle));
        // After the pile has moved and folded this frame (Torch2Input in Update, MemoryGame's fold in Update).
        void LateUpdate(){Follow();}
        void Follow()
        {
            if(!Game||!Game.world)return;
            var pile=Game.world.Pile;
            transform.localPosition=Game.Position;transform.localScale=pile.localScale;
            // A lock from another answer finds it whole: it fades as the light comes up, rather than blinking out.
            bool allowed=!Game.Completed&&(Allowed==null||Allowed());
            if(!allowed)Shown=0;
            else Shown=Mathf.MoveTowards(Shown,Game.Locking?0:Fade(Quaternion.Angle(Game.Rotation,Answer),Near),Time.unscaledDeltaTime/AppearSeconds);
            bool on=Shown>.004f;
            if(body.gameObject.activeSelf!=on)body.gameObject.SetActive(on);
            if(on&&Mathf.Abs(Shown-applied)>.002f){applied=Shown;material.SetColor(BaseColor,MemoryPalette.Alpha(colour,colour.a*Shown));}
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}
