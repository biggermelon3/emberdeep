using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FireRescue
{
    // The level gym's scene (Assets/FireRescue/Scenes/EmberdeepLevelGym.unity, not in the build list) and the live board
    // in it (Docs/Emberdeep/LevelGym.md): the selected level built in edit mode with the game's own pieces, as the
    // fireground builds it in Plan: the hex tiles with their heights and tile props (EmberdeepHexTileView), the grass
    // (EmberdeepGrassView), the authored trees (the starting fires glowing) and cabins, the sheep at their Plan spots
    // (EmberdeepSheepView), the weathervane on a windy level, and a sun at the level's hour (EmberdeepTimeOfDay). Board
    // space is arena space at scale 1 (1 unit = FireMiniature.Scale m). Everything built is DontSave: the scene file holds
    // only its root.
    public sealed class EmberdeepGymPreview
    {
        public const string ScenePath="Assets/FireRescue/Scenes/EmberdeepLevelGym.unity", RootName="Emberdeep level gym";
        const HideFlags Temp=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;

        public Transform Root {get;private set;}
        public FireRun Run {get;private set;}
        public EmberdeepHexBoard Board=>Run!=null?Run.Board:null;
        public string Error {get;private set;}
        public double BuildMilliseconds {get;private set;}
        public int Vertices=>tiles && tiles.Mesh?tiles.Mesh.vertexCount:0;
        public float Hour {get;private set;}=-1;

        Transform built,forest,cabins;Light sun;
        EmberdeepHexTileView tiles;EmberdeepGrassView grass;EmberdeepWeathervane vane;EmberdeepSheepView sheep;
        string forestKey,cabinKey,sheepKey;
        MaterialPropertyBlock tint;

        // ---- The scene ----------------------------------------------------------------------------------------------
        public static Transform FindRoot()
        {
            for(int s=0;s<SceneManager.sceneCount;s++)
            {
                var scene=SceneManager.GetSceneAt(s);if(!scene.isLoaded)continue;
                foreach(var go in scene.GetRootGameObjects())if(go.name==RootName)return go.transform;
            }
            return null;
        }
        public static bool SceneOpen=>FindRoot();
        // Opens the gym scene (creating it the first time), after asking to save the open scenes. False: the user cancelled.
        public static bool OpenScene()
        {
            if(SceneOpen)return true;
            if(EditorApplication.isPlayingOrWillChangePlaymode)return false;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return false;
            if(!System.IO.File.Exists(ScenePath))CreateScene();
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            return SceneOpen;
        }
        // The scene file: one empty root (the board is built under it, unsaved), flat ambient. Not in the build list.
        public static void CreateScene()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject(RootName);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.64f,.69f,.66f);
            RenderSettings.skybox=null;RenderSettings.fog=false;
            EditorSceneManager.SaveScene(scene,ScenePath);
        }

        // ---- Build --------------------------------------------------------------------------------------------------
        // Rebuilds the board for the asset at a campaign slot (rewards and the default hour read it). False (Error says why):
        // the level cannot lay out yet (no trees, a field tile outside its field): the last board stays.
        public bool Build(EmberdeepLevelAsset asset,int stage)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();Error=null;
            if(!Root)Root=FindRoot();
            if(!Root || !asset){Error=!asset?"no level":"the gym scene is not open";return false;}
            FireRun run;
            try{run=EmberdeepLevelTools.BuildRun(asset,Mathf.Max(0,stage));}
            catch(System.Exception e){Error=e is System.ArgumentException?e.Message:"the level did not lay out: "+e.Message;return false;}
            Run=run;
            EnsureParts();
            tiles.Build(run);tiles.Tick(run,1);
            grass.Build(run);grass.Tick(run,1);
            BuildForest(run);BuildCabins(run);BuildSheep(run);
            Silence(built);
            vane.gameObject.SetActive(run.WindyLevel);
            if(run.WindyLevel){vane.Place(run);vane.Settle(run);}
            ApplyHour(EmberdeepTimeOfDay.HourOf(run.Level,Mathf.Max(0,stage)));
            BuildMilliseconds=clock.Elapsed.TotalMilliseconds;
            SceneView.RepaintAll();
            return true;
        }
        void EnsureParts()
        {
            if(built)return;
            tint??=new MaterialPropertyBlock();
            // A board left by an earlier gym (a domain reload drops this object but not the scene's unsaved children).
            for(int i=Root.childCount-1;i>=0;i--)if(Root.GetChild(i).name.StartsWith("Board preview"))Release(Root.GetChild(i).gameObject);
            built=Make("Board preview (built by the gym, not saved)",Root);
            tiles=Make("Hex tiles",built).gameObject.AddComponent<EmberdeepHexTileView>();Awake(tiles);
            grass=Make("Grass patches",built).gameObject.AddComponent<EmberdeepGrassView>();Awake(grass);
            forest=Make("Trees",built);cabins=Make("Cabins",built);
            vane=new GameObject("Rooster weathervane"){hideFlags=Temp}.AddComponent<EmberdeepWeathervane>();vane.Build(built);
            foreach(var t in vane.GetComponentsInChildren<Transform>(true))t.gameObject.hideFlags=Temp;
            var light=Make("Gym sun (the level's hour)",built);sun=light.gameObject.AddComponent<Light>();
            light.localPosition=new Vector3(0,30,-30); // a directional light: only its rotation counts; its icon stays out of the board's way
            sun.type=LightType.Directional;sun.shadows=LightShadows.Soft;
            forestKey=cabinKey=sheepKey=null;
            SceneVisibilityManager.instance.DisablePicking(built.gameObject,true);
        }
        static Transform Make(string name,Transform parent)
        {
            var go=new GameObject(name){hideFlags=Temp};go.transform.SetParent(parent,false);return go.transform;
        }
        // The views build their mesh and material in Awake, which edit mode never sends.
        static void Awake(MonoBehaviour view)=>view.GetType().GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)?.Invoke(view,null);

        // As FireRescueGame.BuildIncident: each tree's own look (item 4 2026-12-06: EmberdeepTreeLook, laid out by the run
        // from the level and its tiles, so the gym shows the game's trees), starting fires glowing.
        void BuildForest(FireRun run)
        {
            var key=new StringBuilder(run.TreeLookKey).Append('|');
            foreach(var t in run.Trees)key.Append(t.Position.x.ToString("0.00")).Append(',').Append(t.Position.y.ToString("0.000")).Append(',').Append(t.Position.z.ToString("0.00")).Append(t.State==TreeState.Burning?'F':'T').Append(';');
            if(key.ToString()==forestKey)return;
            forestKey=key.ToString();Clear(forest);
            var art=EmberdeepArtLibrary.Load();
            for(int i=0;i<run.Trees.Length;i++)
            {
                var data=run.Trees[i];var root=Make("Tree "+i,forest);root.localPosition=data.Position-Vector3.up*.7f;
                var look=run.TreeLook(i);
                var model=art?art.Create(look.Model,root,Vector3.zero):null;
                if(model)EmberdeepTreeLook.Apply(model,look);
                else{model=GameObject.CreatePrimitive(PrimitiveType.Capsule).transform;model.SetParent(root,false);model.localPosition=Vector3.up*.9f*look.Height;model.localScale=new Vector3(.7f,.9f,.7f)*look.Height;model.localRotation=Quaternion.Euler(0,look.Yaw,0);Object.DestroyImmediate(model.GetComponent<Collider>());}
                foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.hideFlags=Temp;
                tint.Clear();tint.SetFloat("_Heat",data.State==TreeState.Burning?Mathf.Lerp(EmberdeepTreeReadout.MinimumHeatTint,1,Mathf.Clamp01(data.Heat/100)):0);
                tint.SetFloat("_Wetness",0);tint.SetFloat("_Ember",0);tint.SetFloat("_Scorch",0);tint.SetFloat("_Fade",0);
                var crown=EmberdeepTreeLook.Crown(model);
                foreach(var r in model.GetComponentsInChildren<Renderer>(true))if(r!=crown)r.SetPropertyBlock(tint);
                if(crown)EmberdeepTreeLook.TintCrown(crown,tint,EmberdeepTreeLook.CrownColors(crown,look));
            }
        }
        void BuildCabins(FireRun run)
        {
            // As FireDiorama.BuildCabin: the kit's cabin at FireDiorama.CabinScale, turned to its facing (the gym's Turn cabin).
            var key=new StringBuilder();foreach(var p in run.Props)key.Append(p.Kind).Append(p.Position.ToString("F3")).Append('@').Append(p.Yaw.ToString("0.###")).Append(';');
            if(key.ToString()==cabinKey)return;
            cabinKey=key.ToString();Clear(cabins);
            var art=EmberdeepArtLibrary.Load();
            for(int i=0;i<run.Props.Length;i++)
            {
                var p=run.Props[i];if(p.Kind!=FirePropKind.Cabin)continue;
                var root=Make("Cabin "+i,cabins);root.localPosition=new Vector3(p.Position.x,p.Position.y-.7f,p.Position.z);
                var model=FireDiorama.CreateCabin(art,root,p.Yaw);
                if(!model)
                {
                    model=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;model.SetParent(root,false);Object.DestroyImmediate(model.GetComponent<Collider>());
                    model.localPosition=Vector3.up*.4f*FireDiorama.CabinScale;model.localScale=new Vector3(.9f,.8f,.8f)*FireDiorama.CabinScale;model.localRotation=Quaternion.Euler(0,p.Yaw,0);
                }
                foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.hideFlags=Temp;
            }
        }
        // The sheep where the Plan puts them (the waiting flock), rebuilt only when that changes.
        void BuildSheep(FireRun run)
        {
            var key=new StringBuilder();foreach(var a in run.Animals)key.Append(a.Position.ToString("F3")).Append(a.Home.ToString("F3")).Append(';');
            if(key.ToString()==sheepKey && sheep)return;
            sheepKey=key.ToString();
            if(sheep){Release(sheep.gameObject);sheep=null;}
            if(run.Animals.Length==0)return;
            try
            {
                sheep=Make("Sheep",built).gameObject.AddComponent<EmberdeepSheepView>();sheep.Initialize(run);
                foreach(var t in sheep.GetComponentsInChildren<Transform>(true))t.gameObject.hideFlags=Temp;
            }
            catch(System.Exception e){Debug.LogWarning("Emberdeep level gym: the sheep preview failed ("+e.Message+")");if(sheep)Release(sheep.gameObject);sheep=null;}
        }
        // The sun, ambient and board grade at an hour (as EmberdeepDaylight shows a level).
        public void ApplyHour(float hour)
        {
            Hour=hour;if(!sun)return;
            var look=EmberdeepTimeOfDay.At(hour);
            sun.color=look.Sun;sun.intensity=look.Intensity;sun.shadowStrength=look.Shadow;sun.transform.localRotation=EmberdeepTimeOfDay.SunRotation(look);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=look.Ambient;
            Shader.SetGlobalVector(EmberdeepTimeOfDay.DayGradeId,look.Grade);
            SceneView.RepaintAll();
        }

        // The vane's gust and the flock's voices never play in edit mode; their AudioSources only draw a speaker icon.
        static void Silence(Transform root)
        {
            foreach(var a in root.GetComponentsInChildren<AudioSource>(true)){var clip=a.clip;Object.DestroyImmediate(a);if(clip && !EditorUtility.IsPersistent(clip))Object.DestroyImmediate(clip);}
        }

        // ---- Teardown -----------------------------------------------------------------------------------------------
        static void Clear(Transform parent)
        {
            for(int i=parent.childCount-1;i>=0;i--)Release(parent.GetChild(i).gameObject);
        }
        // Destroys a built object and the meshes, materials and clips it made (persistent assets stay).
        static void Release(GameObject go)
        {
            var owned=new HashSet<Object>();
            foreach(var f in go.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh && !EditorUtility.IsPersistent(f.sharedMesh))owned.Add(f.sharedMesh);
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials)if(m && !EditorUtility.IsPersistent(m))owned.Add(m);
            foreach(var a in go.GetComponentsInChildren<AudioSource>(true))if(a.clip && !EditorUtility.IsPersistent(a.clip))owned.Add(a.clip);
            Object.DestroyImmediate(go);
            foreach(var o in owned)if(o)Object.DestroyImmediate(o);
        }
        public void Dispose()
        {
            if(built)Release(built.gameObject);
            built=null;tiles=null;grass=null;vane=null;sheep=null;sun=null;Run=null;forestKey=cabinKey=sheepKey=null;
            EmberdeepTimeOfDay.ClearGlobals();
        }

        // ---- Camera -------------------------------------------------------------------------------------------------
        // The seated player's eye at the default play area (EmberdeepBoardLayout: front row EyeToFrontRow + DefaultDistance
        // ahead, board top EyeDrop - DefaultHeight under the eye), looking at the middle of the field; or straight down.
        public static Vector3 SeatEye=>new Vector3(0,(EmberdeepBoardLayout.EyeDrop-EmberdeepPlayArea.DefaultHeight)/FireMiniature.Scale,
            EmberdeepBoardLayout.FrontRowZ-(EmberdeepBoardLayout.EyeToFrontRow+EmberdeepPlayArea.DefaultDistance)/FireMiniature.Scale);
        public static readonly Vector3 FieldMiddle=new Vector3(0,0,EmberdeepBoardLayout.FrontRowZ+1.7f);
        public static void SeatView(SceneView view,Transform root)
        {
            if(!view)return;
            var eye=Point(root,SeatEye);var at=Point(root,FieldMiddle);var rotation=Quaternion.LookRotation(at-eye);
            float fov=view.cameraSettings.fieldOfView;float distance=(at-eye).magnitude;
            view.orthographic=false;
            view.LookAt(at,rotation,distance*Mathf.Sin(fov*.5f*Mathf.Deg2Rad),false,true); // SceneView: distance = size / sin(fov / 2)
        }
        public static void TopView(SceneView view,Transform root)
        {
            if(!view)return;
            view.LookAt(Point(root,new Vector3(0,0,5.6f)),Quaternion.Euler(90,0,0),Scale(root)*6.2f,true,true);
        }
        static Vector3 Point(Transform root,Vector3 p)=>root?root.TransformPoint(p):p;
        static float Scale(Transform root)=>root?root.lossyScale.x:1;
    }
}
