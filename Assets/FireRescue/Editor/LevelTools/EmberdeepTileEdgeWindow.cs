using System.Globalization;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace FireRescue
{
    // Tile edges and grass colours (owner 2026-12-05: "make me a slider to adjust it myself", then "an option for the
    // grass tile's ground and the grass model's colour"): the grass tile's green edge and every other tile's light-brown
    // edge (darkness, strength, width, seam), and the grass tile's ground, turf and blades. Everything shows at once on the
    // Level Gym's board (edit mode) or the running board (Play mode). Save writes the values where the game reads them:
    // the shader's defaults (Emberdeep/Hex Tiles: edges, turf), EmberdeepHexTileView.GrassGroundDefault (ground) and
    // EmberdeepGrassView.Pigment (blades; those two are C#, so Unity recompiles). Reset goes back to the saved values.
    public sealed class EmberdeepTileEdgeWindow : EditorWindow
    {
        public const string MenuPath="MetaHackathon/Emberdeep Tile Edges";
        [MenuItem(MenuPath,false,201)]
        public static EmberdeepTileEdgeWindow Open()
        {
            var window=GetWindow<EmberdeepTileEdgeWindow>("Tile Edges");window.minSize=new Vector2(340,430);
            return window;
        }

        // The grass edge's darkness runs from this light green to this dark green.
        static readonly Color LightGreen=new Color(.66f,.80f,.40f),DarkGreen=new Color(.20f,.32f,.09f);
        static readonly string[] Floats={"_GrassEdgeTint","_GrassEdgeFrom","_EdgeTint","_EdgeFrom","_SeamDark"};
        static readonly string[] Colors={"_GrassEdgeColor","_EdgeColor","_TurfColor"};
        bool moreGrass,moreOther;string note;Vector2 scroll;

        void OnEnable()=>EditorApplication.playModeStateChanged+=PlayModeChanged;
        void OnDisable()=>EditorApplication.playModeStateChanged-=PlayModeChanged;
        void PlayModeChanged(PlayModeStateChange _)=>Repaint();

        void OnGUI()
        {
            var tiles=Board(out var run,out var grass);
            var material=tiles?tiles.GetComponent<MeshRenderer>().sharedMaterial:null;
            var blades=grass?grass.Material:null;
            EditorGUILayout.HelpBox(material
                ?(EditorApplication.isPlaying?"Previewing on the running board.":"Previewing on the Level Gym board.")+" Press Save to keep the values.":
                "Open MetaHackathon > Emberdeep Level Gym, or enter Play mode, to see the board.",material?MessageType.None:MessageType.Info);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            bool rebuild=false;
            using(new EditorGUI.DisabledScope(!material))
            {
                EditorGUILayout.LabelField("Grass tile edge  草地边框",EditorStyles.boldLabel);
                var green=material?material.GetColor("_GrassEdgeColor"):LightGreen;
                EditorGUI.BeginChangeCheck();
                float darkness=EditorGUILayout.Slider("Darkness  深浅",Along(green,LightGreen,DarkGreen),0,1);
                if(EditorGUI.EndChangeCheck())Set(material,"_GrassEdgeColor",Color.Lerp(LightGreen,DarkGreen,darkness));
                FloatSlider(material,"_GrassEdgeTint","Strength  浓淡",0,1);
                WidthSlider(material,"_GrassEdgeFrom");
                moreGrass=EditorGUILayout.Foldout(moreGrass,"Exact colour");
                if(moreGrass)ColorRow(material,"_GrassEdgeColor","Colour  颜色");

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Other tiles' edge  其它格子边框",EditorStyles.boldLabel);
                ColorRow(material,"_EdgeColor","Colour  颜色");
                FloatSlider(material,"_EdgeTint","Strength  浓淡",0,1);
                WidthSlider(material,"_EdgeFrom");
                moreOther=EditorGUILayout.Foldout(moreOther,"Seam");
                if(moreOther)FloatSlider(material,"_SeamDark","Seam darkness  缝的深浅",0,1);

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Grass tile colours  草地颜色",EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                var ground=EditorGUILayout.ColorField(new GUIContent("Ground  地面","The tile's own colour under the turf and blades"),EmberdeepHexTileView.GrassGround,true,false,false);
                if(EditorGUI.EndChangeCheck()){ground.a=1;EmberdeepHexTileView.GrassGround=ground;rebuild=true;}
                ColorRow(material,"_TurfColor","Turf  草皮");
                using(new EditorGUI.DisabledScope(!blades))
                {
                    EditorGUI.BeginChangeCheck();
                    var blade=EditorGUILayout.ColorField(new GUIContent("Blades  草模型"),blades?blades.GetColor("_BaseColor"):EmberdeepGrassView.Pigment,true,false,false);
                    if(EditorGUI.EndChangeCheck() && blades){blade.a=1;blades.SetColor("_BaseColor",blade);SceneView.RepaintAll();}
                }
            }
            EditorGUILayout.EndScrollView();

            using(new EditorGUI.DisabledScope(!material))
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Save  保存",GUILayout.Height(26)))note=Save(material,blades);
                if(GUILayout.Button("Reset  恢复",GUILayout.Height(26))){ResetAll(material,blades);rebuild=true;note="Back to the saved values.";}
            }
            if(!string.IsNullOrEmpty(note))EditorGUILayout.LabelField(note,EditorStyles.wordWrappedMiniLabel);
            if(rebuild && tiles && run!=null){tiles.Build(run);SceneView.RepaintAll();}
        }

        // Where c sits from a (0) to b (1), clamped.
        static float Along(Color c,Color a,Color b)
        {
            var d=new Vector3(b.r-a.r,b.g-a.g,b.b-a.b);var p=new Vector3(c.r-a.r,c.g-a.g,c.b-a.b);
            return Mathf.Clamp01(Vector3.Dot(p,d)/Mathf.Max(1e-5f,d.sqrMagnitude));
        }
        static void Set(Material m,string id,Color c){if(!m)return;c.a=1;m.SetColor(id,c);SceneView.RepaintAll();}
        static void FloatSlider(Material m,string id,string label,float min,float max)
        {
            EditorGUI.BeginChangeCheck();
            float v=EditorGUILayout.Slider(label,m?m.GetFloat(id):min,min,max);
            if(EditorGUI.EndChangeCheck() && m){m.SetFloat(id,v);SceneView.RepaintAll();}
        }
        // Width = how far in from the edge the band reaches (the shader keeps where it starts: 1 - width).
        static void WidthSlider(Material m,string fromId)
        {
            EditorGUI.BeginChangeCheck();
            float width=EditorGUILayout.Slider("Width  宽度",m?1-m.GetFloat(fromId):.2f,0,.5f);
            if(EditorGUI.EndChangeCheck() && m){m.SetFloat(fromId,1-width);SceneView.RepaintAll();}
        }
        static void ColorRow(Material m,string id,string label)
        {
            EditorGUI.BeginChangeCheck();
            var c=EditorGUILayout.ColorField(new GUIContent(label),m?m.GetColor(id):Color.black,true,false,false);
            if(EditorGUI.EndChangeCheck())Set(m,id,c);
        }

        static void ResetAll(Material m,Material blades)
        {
            EmberdeepHexTileView.GrassGround=EmberdeepHexTileView.GrassGroundDefault;
            if(blades)blades.SetColor("_BaseColor",EmberdeepGrassView.Pigment);
            if(!m)return;var shader=m.shader;
            foreach(var id in Colors){int i=shader.FindPropertyIndex(id);if(i>=0)m.SetColor(id,(Color)shader.GetPropertyDefaultVectorValue(i));}
            foreach(var id in Floats){int i=shader.FindPropertyIndex(id);if(i>=0)m.SetFloat(id,shader.GetPropertyDefaultFloatValue(i));}
            SceneView.RepaintAll();
        }

        static string F(float v)=>v.ToString("0.00",CultureInfo.InvariantCulture).TrimStart('0');
        static bool Same(Color a,Color b)=>F(a.r)==F(b.r) && F(a.g)==F(b.g) && F(a.b)==F(b.b);

        // Writes the values where the game reads them; then Unity reimports (and recompiles if a C# file changed).
        static string Save(Material m,Material blades)
        {
            if(!m)return "No board to read from.";
            int saved=0,wanted=Colors.Length+Floats.Length;
            string path=AssetDatabase.GetAssetPath(m.shader);
            string text=System.IO.File.ReadAllText(path);
            foreach(var id in Colors)
            {
                var c=m.GetColor(id);
                var re=new Regex("("+Regex.Escape(id)+"\\(\"[^\"]*\",\\s*Color\\)\\s*=\\s*)\\([^)]*\\)");
                if(re.IsMatch(text)){text=re.Replace(text,"${1}("+F(c.r)+","+F(c.g)+","+F(c.b)+",1)",1);saved++;}
            }
            foreach(var id in Floats)
            {
                var re=new Regex("("+Regex.Escape(id)+"\\(\"[^\"]*\",\\s*Range\\([^)]*\\)\\)\\s*=\\s*)[-0-9.]+");
                if(re.IsMatch(text)){text=re.Replace(text,"${1}"+F(m.GetFloat(id)),1);saved++;}
            }
            System.IO.File.WriteAllText(path,text);
            AssetDatabase.ImportAsset(path);
            // The two C# colours, only when they changed (a C# save makes Unity recompile).
            wanted+=2;
            saved+=SaveCode("EmberdeepHexTileView","GrassGroundDefault=new Color(",EmberdeepHexTileView.GrassGround,EmberdeepHexTileView.GrassGroundDefault);
            var blade=blades?blades.GetColor("_BaseColor"):EmberdeepGrassView.Pigment;
            saved+=SaveCode("EmberdeepGrassView","static readonly Color Pigment=new Color(",blade,EmberdeepGrassView.Pigment);
            return saved==wanted?"Saved: the game uses these now. (If the ground or blades changed, Unity recompiles.)":"Saved "+saved+" of "+wanted+" values; check the files.";
        }
        // 1 when the line was found (and rewritten if the colour changed), else 0.
        static int SaveCode(string script,string before,Color value,Color saved)
        {
            string path=null;
            foreach(var guid in AssetDatabase.FindAssets(script+" t:MonoScript"))
            {
                var p=AssetDatabase.GUIDToAssetPath(guid);if(p.EndsWith("/"+script+".cs")){path=p;break;}
            }
            if(path==null)return 0;
            string text=System.IO.File.ReadAllText(path);
            var re=new Regex("("+Regex.Escape(before)+")[^)]*(\\))");
            if(!re.IsMatch(text))return 0;
            if(Same(value,saved))return 1;
            text=re.Replace(text,"${1}"+F(value.r)+"f,"+F(value.g)+"f,"+F(value.b)+"f${2}",1);
            System.IO.File.WriteAllText(path,text);
            AssetDatabase.ImportAsset(path);
            return 1;
        }

        // The board to preview: the running game's in Play mode, else the Level Gym's.
        static EmberdeepHexTileView Board(out FireRun run,out EmberdeepGrassView grass)
        {
            run=null;grass=null;
            if(EditorApplication.isPlaying)
            {
                var game=Object.FindFirstObjectByType<FireRescueGame>();
                if(!game || !game.HexTiles)return null;
                run=game.Run;grass=game.GrassView;return game.HexTiles;
            }
            var gym=EmberdeepLevelGym.Instance;var root=EmberdeepGymPreview.FindRoot();
            if(!root)return null;
            if(gym!=null && gym.Preview!=null)run=gym.Preview.Run;
            grass=root.GetComponentInChildren<EmberdeepGrassView>(true);
            return root.GetComponentInChildren<EmberdeepHexTileView>(true);
        }
    }
}
