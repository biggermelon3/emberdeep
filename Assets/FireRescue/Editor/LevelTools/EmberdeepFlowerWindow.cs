using System.Globalization;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace FireRescue
{
    // Lawn flowers (owner 2026-12-05: "this flower is ugly ... clump by clump might look better", then "too scattered, can
    // you make a previewer"): sliders for EmberdeepHexTileView.Flowers (EmberdeepTileDecor.cs) that rebuild the Level
    // Gym's board (edit mode) or the running board (Play mode) as they move, a few presets (Old = the 12-05 scattered look,
    // for before / after), Another (a new arrangement of the same look) and the board's vertex and prop-triangle counts
    // against the budget test's. Save rewrites FlowerDefault's line in EmberdeepTileDecor.cs (Unity recompiles); Reset
    // goes back to the saved look.
    public sealed class EmberdeepFlowerWindow : EditorWindow
    {
        public const string MenuPath="MetaHackathon/Emberdeep Tile Flowers";
        // EmberdeepHexBoardPlayTests' budgets (whole tile mesh, props).
        const int VertexBudget=30000,DecorTriangleBudget=20000;
        [MenuItem(MenuPath,false,202)]
        public static EmberdeepFlowerWindow Open()
        {
            var window=GetWindow<EmberdeepFlowerWindow>("Tile Flowers");window.minSize=new Vector2(340,520);
            return window;
        }

        // Starting points (the arrangement, Seed, is kept). The old scattered look is the toggle below them.
        static readonly (string name,EmberdeepHexTileView.FlowerLook look)[] Presets=
        {
            ("一簇一簇  Clumps",new EmberdeepHexTileView.FlowerLook{Bare=.45f,Drift=.6f,Clumps=1.2f,FlowersMin=9,FlowersMax=16,Radius=.14f,Size=1f,Offset=.6f,Mix=.12f,Base=.7f,Greens=1.5f,Stray=.08f}),
            ("稀疏  Sparse",new EmberdeepHexTileView.FlowerLook{Bare=.7f,Drift=.5f,Clumps=1f,FlowersMin=6,FlowersMax=11,Radius=.11f,Size=1f,Offset=.6f,Mix=.1f,Base=.6f,Greens=1.2f,Stray=.05f}),
            ("茂密  Lush",new EmberdeepHexTileView.FlowerLook{Bare=.25f,Drift=.6f,Clumps=1.6f,FlowersMin=12,FlowersMax=20,Radius=.16f,Size=1f,Offset=.5f,Mix=.2f,Base=.8f,Greens=1.5f,Stray=.15f}),
        };
        string note;Vector2 scroll;

        void OnEnable()=>EditorApplication.playModeStateChanged+=PlayModeChanged;
        void OnDisable()=>EditorApplication.playModeStateChanged-=PlayModeChanged;
        void PlayModeChanged(PlayModeStateChange _)=>Repaint();

        void OnGUI()
        {
            var tiles=Board(out var run);
            bool live=tiles && run!=null;
            EditorGUILayout.HelpBox(live
                ?(EditorApplication.isPlaying?"Previewing on the running board.":"Previewing on the Level Gym board.")+" Press Save to keep the look.  拖动滑块马上看到效果，满意了点保存。":
                "Open MetaHackathon > Emberdeep Level Gym, or enter Play mode, to see the board.",live?MessageType.None:MessageType.Info);

            var look=EmberdeepHexTileView.Flowers;var was=look;
            using(new EditorGUILayout.HorizontalScope())
            {
                for(int i=0;i<Presets.Length;i++)
                {
                    var p=Presets[i].look;p.Seed=look.Seed;
                    if(GUILayout.Button(Presets[i].name,EditorStyles.miniButton))look=p;
                }
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button(new GUIContent("换一批  Another","Same look, another arrangement"),GUILayout.Height(24)))look.Seed++;
                GUILayout.Label("#"+look.Seed,GUILayout.Width(44));
            }
            EditorGUILayout.Space();

            scroll=EditorGUILayout.BeginScrollView(scroll);
            look.Old=EditorGUILayout.ToggleLeft("旧版（散）对比  Old scattered look, for before / after",look.Old);
            using(new EditorGUI.DisabledScope(look.Old))
            {
                EditorGUILayout.LabelField("Which tiles bloom  哪些格子有花",EditorStyles.boldLabel);
                look.Bare=Slider("没花的格子  Bare tiles","The share of lawn tiles with no clump",look.Bare,0,1);
                look.Drift=Slider("聚成片  Drift","0 any tile may bloom .. 1 flowered tiles gather in patches across the board",look.Drift,0,1);
                look.Clumps=Slider("每格几簇  Clumps per tile","On a flowered tile, on average (at least one)",look.Clumps,1,3);

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("One clump  一簇",EditorStyles.boldLabel);
                float lo=look.FlowersMin,hi=look.FlowersMax;
                using(new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel(new GUIContent("每簇几朵  Flowers","Fewest .. most flowers in a clump"));
                    EditorGUILayout.MinMaxSlider(ref lo,ref hi,1,30);
                    GUILayout.Label(Mathf.RoundToInt(lo)+"–"+Mathf.RoundToInt(hi),GUILayout.Width(44));
                }
                look.FlowersMin=Mathf.Round(lo);look.FlowersMax=Mathf.Max(look.FlowersMin,Mathf.Round(hi));
                look.Radius=Slider("簇的大小  Clump size","A clump's radius (a tile's top is about .51 from centre to edge)",look.Radius,.05f,.24f);
                look.Size=Slider("花的大小  Flower size","Flower height and head",look.Size,.5f,1.8f);
                look.Offset=Slider("离中心  Off centre","0 at the tile centre .. 1 out toward a side (corners, where pieces stand, stay clear)",look.Offset,0,1);
                look.Mix=Slider("杂色  Colour mix","The chance a flower in a clump takes another colour",look.Mix,0,1);
                look.Base=Slider("底下的叶子  Leaf bed","Dark leaves under a clump (0 none)",look.Base,0,1.5f);

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("The rest of the lawn  其它",EditorStyles.boldLabel);
                look.Greens=Slider("三叶草/草丛  Greens","Clover, tufts and pebbles per tile, on average (fewer beside a clump)",look.Greens,0,4);
                look.Stray=Slider("零散单朵  Lone flowers","The chance of a single flower on a tile",look.Stray,0,1);
            }
            EditorGUILayout.EndScrollView();

            if(!Same(look,was))
            {
                EmberdeepHexTileView.Flowers=look;
                if(live){tiles.Build(run);SceneView.RepaintAll();}
                note=null;
            }

            if(live)
            {
                EditorGUILayout.Space();
                var mesh=tiles.Mesh;int vertices=mesh?mesh.vertexCount:0;
                Count("顶点  Vertices",vertices,VertexBudget);
                Count("装饰三角面  Prop triangles",tiles.DecorTriangles,DecorTriangleBudget);
                EditorGUILayout.LabelField("花  Flowers",tiles.FlowerHeads.ToString("N0",CultureInfo.InvariantCulture));
                if(!EditorApplication.isPlaying)EditorGUILayout.LabelField("Other levels can be bigger: check them too before saving.",EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space();
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Save  保存",GUILayout.Height(26)))note=Save(EmberdeepHexTileView.Flowers);
                if(GUILayout.Button("Reset  恢复",GUILayout.Height(26)))
                {
                    EmberdeepHexTileView.Flowers=EmberdeepHexTileView.FlowerDefault;
                    if(live){tiles.Build(run);SceneView.RepaintAll();}
                    note="Back to the saved look.";
                }
            }
            if(!string.IsNullOrEmpty(note))EditorGUILayout.LabelField(note,EditorStyles.wordWrappedMiniLabel);
        }

        static float Slider(string label,string tip,float value,float min,float max)=>EditorGUILayout.Slider(new GUIContent(label,tip),value,min,max);
        static void Count(string label,int value,int budget)
        {
            var style=new GUIStyle(EditorStyles.label);
            if(value>budget)style.normal.textColor=new Color(.95f,.3f,.25f);
            else if(value>budget*.9f)style.normal.textColor=new Color(.95f,.7f,.2f);
            EditorGUILayout.LabelField(label,value.ToString("N0",CultureInfo.InvariantCulture)+" / "+budget.ToString("N0",CultureInfo.InvariantCulture),style);
        }
        static bool Same(EmberdeepHexTileView.FlowerLook a,EmberdeepHexTileView.FlowerLook b)=>Code(a)==Code(b);

        static string F(float v)
        {
            string s=v.ToString("0.###",CultureInfo.InvariantCulture);
            if(s.StartsWith("0."))s=s.Substring(1);else if(s.StartsWith("-0."))s="-"+s.Substring(2);
            return s+"f";
        }
        // The C# for a look, as FlowerDefault's line holds it.
        static string Code(EmberdeepHexTileView.FlowerLook l)=>
            "new FlowerLook{Old="+(l.Old?"true":"false")+",Bare="+F(l.Bare)+",Drift="+F(l.Drift)+",Clumps="+F(l.Clumps)+
            ",FlowersMin="+l.FlowersMin.ToString("0",CultureInfo.InvariantCulture)+",FlowersMax="+l.FlowersMax.ToString("0",CultureInfo.InvariantCulture)+
            ",Radius="+F(l.Radius)+",Size="+F(l.Size)+",Offset="+F(l.Offset)+",Mix="+F(l.Mix)+",Base="+F(l.Base)+",Greens="+F(l.Greens)+
            ",Stray="+F(l.Stray)+",Seed="+l.Seed.ToString(CultureInfo.InvariantCulture)+"}";

        // Rewrites FlowerDefault's line; Unity recompiles and the game builds this look from then on.
        static string Save(EmberdeepHexTileView.FlowerLook look)
        {
            string path=null;
            foreach(var guid in AssetDatabase.FindAssets("EmberdeepTileDecor t:MonoScript"))
            {
                var p=AssetDatabase.GUIDToAssetPath(guid);if(p.EndsWith("/EmberdeepTileDecor.cs")){path=p;break;}
            }
            if(path==null)return "EmberdeepTileDecor.cs not found.";
            string text=System.IO.File.ReadAllText(path);
            var re=new Regex("(FlowerDefault=)new FlowerLook\\{[^}]*\\}");
            if(!re.IsMatch(text))return "FlowerDefault's line not found in "+path+".";
            string code=Code(look);
            if(re.Match(text).Value.EndsWith(code))return "Already saved.";
            text=re.Replace(text,"${1}"+code,1);
            System.IO.File.WriteAllText(path,text);
            AssetDatabase.ImportAsset(path);
            return "Saved: the game uses this look now (Unity recompiles).";
        }

        // The board to preview: the running game's in Play mode, else the Level Gym's.
        static EmberdeepHexTileView Board(out FireRun run)
        {
            run=null;
            if(EditorApplication.isPlaying)
            {
                var game=Object.FindFirstObjectByType<FireRescueGame>();
                if(!game || !game.HexTiles)return null;
                run=game.Run;return game.HexTiles;
            }
            var gym=EmberdeepLevelGym.Instance;var root=EmberdeepGymPreview.FindRoot();
            if(!root)return null;
            if(gym!=null && gym.Preview!=null)run=gym.Preview.Run;
            return root.GetComponentInChildren<EmberdeepHexTileView>(true);
        }
    }
}
