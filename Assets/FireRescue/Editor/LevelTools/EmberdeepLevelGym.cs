using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireRescue
{
    // The Emberdeep level gym (wave 3 of LEVELDATA, 2026-12-05; Docs/Emberdeep/LevelGym.md is the designer's guide): one
    // window (MetaHackathon > Emberdeep Level Gym) and a gym scene that shows the selected level's real board, rebuilt
    // live in edit mode (EmberdeepGymPreview). Painting happens in the Scene view (EmberdeepLevelGym.Scene.cs); the panels
    // (EmberdeepLevelGym.Panels.cs) edit every field, check the level (Validate, Measure par, the fire preview), play it
    // (EmberdeepGymPlay) and order the campaign. Edits go through EmberdeepGymEdit (Undo per stroke). The same window keeps
    // working in Play mode: edits save to the asset and go into the running playtest at its next RESTART LEVEL.
    public sealed partial class EmberdeepLevelGym : EditorWindow
    {
        public const string MenuPath="MetaHackathon/Emberdeep Level Gym";
        [MenuItem(MenuPath,false,200)]
        public static EmberdeepLevelGym Open()
        {
            var window=GetWindow<EmberdeepLevelGym>("Emberdeep Level Gym");window.minSize=new Vector2(430,520);
            if(!EditorApplication.isPlaying)EmberdeepGymPreview.OpenScene();
            window.RebuildSoon(true);window.FrameIfNew();
            return window;
        }

        public enum Tab { Paint, Settings, Test, Order }
        public Tab Panel {get=>tab;set{tab=value;Repaint();}}
        static readonly string[] TabNames={"Paint","Settings","Test","Order"};

        [SerializeField] EmberdeepLevelAsset asset;
        [SerializeField] EmberdeepLevelOrder order;
        [SerializeField] Tab tab;
        [SerializeField] GymBrush brush=GymBrush.Tree;
        [SerializeField] GymTool tool=GymTool.Paint;
        [SerializeField] bool painting=true, showLattice=true, showHeights, showObjects=true, showFireOnBoard=true;
        [SerializeField] int slotOverride=-1;
        [SerializeField] string newName="";
        [SerializeField] bool framed;

        EmberdeepGymPreview preview;
        bool rebuildDue, rebuildForce;double lastBuild;
        Vector2 listScroll, panelScroll;
        [System.NonSerialized] string status;bool statusError;double statusUntil;
        List<GymProblem> problems;bool problemsDue=true;
        public EmberdeepLevelAsset Asset=>asset;
        public EmberdeepGymPreview Preview=>preview;
        internal static EmberdeepLevelGym Instance;

        // The campaign slot the level plays and measures at: the chosen one, else its own in the order, else 0.
        public int Slot=>slotOverride>=0?slotOverride:Mathf.Max(0,EmberdeepGymEdit.SlotOf(Order,asset));
        EmberdeepLevelOrder Order=>order?order:order=EmberdeepLevelTools.Order;

        // ---- Lifetime -----------------------------------------------------------------------------------------------
        void OnEnable()
        {
            Instance=this;titleContent=new GUIContent("Emberdeep Level Gym");
            preview??=new EmberdeepGymPreview();
            SceneView.duringSceneGui+=OnSceneGUI;
            Undo.undoRedoPerformed+=OnUndo;
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=PlayModeChanged;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened+=SceneOpened;
            UnityEditor.ShortcutManagement.ShortcutManager.RegisterContext(shortcuts);
            if(!asset)Select(FirstLevel());
            RebuildSoon(true);
        }
        void OnDisable()
        {
            SceneView.duringSceneGui-=OnSceneGUI;
            Undo.undoRedoPerformed-=OnUndo;
            EditorApplication.update-=Tick;
            EditorApplication.playModeStateChanged-=PlayModeChanged;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened-=SceneOpened;
            UnityEditor.ShortcutManagement.ShortcutManager.UnregisterContext(shortcuts);
            if(!EditorApplication.isPlayingOrWillChangePlaymode)preview?.Dispose();
            if(Instance==this)Instance=null;
        }
        void SceneOpened(UnityEngine.SceneManagement.Scene scene,UnityEditor.SceneManagement.OpenSceneMode mode){preview?.Dispose();RebuildSoon(true);}
        void PlayModeChanged(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredEditMode){RebuildSoon(true);problemsDue=true;}
            if(state==PlayModeStateChange.ExitingEditMode)preview?.Dispose();
            Repaint();
        }
        void OnUndo()
        {
            if(!asset)return;
            asset.Invalidate();Edited(false);
        }
        EmberdeepLevelAsset FirstLevel()
        {
            var o=Order;if(o)foreach(var l in o.Levels)if(l)return l;
            var all=EmberdeepLevelTools.AllLevels();return all.Count>0?all[0]:null;
        }
        public void Select(EmberdeepLevelAsset level)
        {
            if(level==asset && level)return;
            asset=level;slotOverride=-1;clip=null;selection=null;fire=null;parResult=null;parBot=null;problemsDue=true;
            serialized=null;mapExport=null;
            RebuildSoon(true);Repaint();
        }
        // After any edit: rebuild the board, check again, hand the level to a running playtest.
        internal void Edited(bool soon=true)
        {
            problemsDue=true;fire=null;
            if(asset && EditorApplication.isPlaying){EmberdeepLevelTools.Save(asset);if(EmberdeepGymPlay.Apply(asset))Say("Saved. RESTART LEVEL (or Restart level in Test) to play the edit.");}
            RebuildSoon(!soon);Repaint();
        }
        void RebuildSoon(bool now=false){rebuildDue=true;rebuildForce|=now;}
        void Tick()
        {
            double t=EditorApplication.timeSinceStartup;
            if(rebuildDue && !EditorApplication.isPlayingOrWillChangePlaymode && (rebuildForce || (!stroking && t-lastBuild>.05) || t-lastBuild>.12))
            {
                rebuildDue=rebuildForce=false;lastBuild=t;
                if(asset && EmberdeepGymPreview.SceneOpen)
                {
                    if(!preview.Build(asset,Slot))Say(preview.Error,true);
                    else if(statusError && status==lastBuildError)status=null;
                    lastBuildError=preview.Error;
                    ApplyHourPreview();
                }
                Repaint();
            }
            if(problemsDue && asset && !stroking){problemsDue=false;problems=EmberdeepGymEdit.Problems(asset,Slot,ZhFont,preview!=null?preview.Vertices:0);Repaint();}
            TickFire(t);
            if(!string.IsNullOrEmpty(status) && t>statusUntil){status=null;Repaint();}
        }
        [System.NonSerialized] string lastBuildError;
        void FrameIfNew()
        {
            if(framed || !EmberdeepGymPreview.SceneOpen)return;
            framed=true;EmberdeepGymPreview.SeatView(SceneView.lastActiveSceneView,EmberdeepGymPreview.FindRoot());
        }
        void Say(string message,bool error=false){status=message;statusError=error;statusUntil=EditorApplication.timeSinceStartup+(error?8:5);Repaint();}
        static Font zhFont;
        static Font ZhFont=>zhFont?zhFont:zhFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/FireRescue/Localization/Fonts/ZCOOLXiaoWei-Regular.ttf");

        // ---- Window -------------------------------------------------------------------------------------------------
        void OnGUI()
        {
            Styles.Init();
            DrawToolbar();
            if(!string.IsNullOrEmpty(status))EditorGUILayout.HelpBox(status,statusError?MessageType.Warning:MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            DrawLevels();
            EditorGUILayout.BeginVertical();
            if(!asset){EditorGUILayout.HelpBox("Pick a level on the left, or make one with New.",MessageType.Info);EditorGUILayout.EndVertical();EditorGUILayout.EndHorizontal();return;}
            DrawHeader();
            tab=(Tab)GUILayout.Toolbar((int)tab,TabNames,GUILayout.Height(24));
            panelScroll=EditorGUILayout.BeginScrollView(panelScroll,GUIStyle.none,GUI.skin.verticalScrollbar); // vertical only: the panels wrap
            switch(tab)
            {
                case Tab.Paint:DrawPaint();break;
                case Tab.Settings:DrawSettings();break;
                case Tab.Test:DrawTest();break;
                case Tab.Order:DrawOrder();break;
            }
            EditorGUILayout.EndScrollView();
            DrawStats();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }
        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            bool play=EditorApplication.isPlaying;
            using(new EditorGUI.DisabledScope(play))
            {
                if(!EmberdeepGymPreview.SceneOpen){if(GUILayout.Button("Open gym scene",EditorStyles.toolbarButton)){EmberdeepGymPreview.OpenScene();RebuildSoon(true);FrameIfNew();}}
                else
                {
                    if(GUILayout.Button(new GUIContent("Seat view","The seated player's eye at the default play area"),EditorStyles.toolbarButton))EmberdeepGymPreview.SeatView(SceneView.lastActiveSceneView,EmberdeepGymPreview.FindRoot());
                    if(GUILayout.Button(new GUIContent("Top view","Straight down, orthographic"),EditorStyles.toolbarButton))EmberdeepGymPreview.TopView(SceneView.lastActiveSceneView,EmberdeepGymPreview.FindRoot());
                    if(GUILayout.Button(new GUIContent("Rebuild","Build the board again"),EditorStyles.toolbarButton))RebuildSoon(true);
                }
            }
            GUILayout.FlexibleSpace();
            if(play)GUILayout.Label(EmberdeepGymPlay.Playing(asset)?"PLAYING this level: edits save, RESTART LEVEL plays them":"Play mode",EditorStyles.miniBoldLabel);
            else if(EmberdeepGymPreview.SceneOpen)painting=GUILayout.Toggle(painting,new GUIContent(painting?"Painting ON":"Painting off","Paint in the Scene view (Esc there turns it off)"),EditorStyles.toolbarButton,GUILayout.Width(90));
            EditorGUILayout.EndHorizontal();
        }
        void DrawHeader()
        {
            EditorGUILayout.BeginHorizontal();
            bool dirty=EditorUtility.IsDirty(asset);
            int slot=EmberdeepGymEdit.SlotOf(Order,asset);
            GUILayout.Label((slot>=0?(slot+1)+"  ":"")+asset.NameEn+(dirty?"  *":""),Styles.Title);
            GUILayout.FlexibleSpace();
            using(new EditorGUI.DisabledScope(!dirty))
                if(GUILayout.Button(new GUIContent("Save","Write the level asset to disk (Ctrl+S saves too)"),GUILayout.Width(60))){EmberdeepLevelTools.Save(asset);Say("Saved "+AssetDatabase.GetAssetPath(asset));}
            if(GUILayout.Button(new GUIContent("Ping","Show the asset in the Project window"),GUILayout.Width(44)))EditorGUIUtility.PingObject(asset);
            EditorGUILayout.EndHorizontal();
            GUILayout.Label($"{asset.Id}   ·   {AssetDatabase.GetAssetPath(asset)}   ·   {(slot>=0?"slot "+(slot+1)+" of the order":"not in the order")}",EditorStyles.miniLabel);
        }

        // ---- Levels -------------------------------------------------------------------------------------------------
        void DrawLevels()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(190));
            GUILayout.Label("Levels",EditorStyles.boldLabel);
            var all=EmberdeepLevelTools.AllLevels();var o=Order;
            all.Sort((a,b)=>
            {
                int sa=EmberdeepGymEdit.SlotOf(o,a),sb=EmberdeepGymEdit.SlotOf(o,b);
                if(sa<0)sa=1000;if(sb<0)sb=1000;
                return sa!=sb?sa.CompareTo(sb):string.CompareOrdinal(a.NameEn,b.NameEn);
            });
            listScroll=EditorGUILayout.BeginScrollView(listScroll,GUILayout.ExpandHeight(true));
            foreach(var l in all)
            {
                int slot=EmberdeepGymEdit.SlotOf(o,l);
                var label=new GUIContent((slot>=0?(slot+1).ToString().PadLeft(2):" –")+"  "+l.NameEn+(EditorUtility.IsDirty(l)?" *":""),l.Id+"\n"+AssetDatabase.GetAssetPath(l));
                if(GUILayout.Toggle(l==asset,label,Styles.ListItem) && l!=asset)Select(l);
            }
            EditorGUILayout.EndScrollView();
            var picked=(EmberdeepLevelAsset)EditorGUILayout.ObjectField(GUIContent.none,asset,typeof(EmberdeepLevelAsset),false);
            if(picked!=asset)Select(picked);
            GUILayout.Space(4);
            GUILayout.Label(new GUIContent("New level (name)","A CAPS name; the id and file name follow from it"),EditorStyles.miniBoldLabel);
            newName=EditorGUILayout.TextField(newName);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newName)))
                if(GUILayout.Button(new GUIContent("New","A small starter grove (6 columns, two fires, two sheep) in "+EmberdeepLevelTools.LevelFolder)))NewLevel(null);
            using(new EditorGUI.DisabledScope(!asset))
                if(GUILayout.Button(new GUIContent("Duplicate","A copy of this level with the new name (or NAME COPY)")))NewLevel(asset);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
        void NewLevel(EmberdeepLevelAsset from)
        {
            string name=string.IsNullOrWhiteSpace(newName)?(from?from.NameEn+" COPY":"NEW LEVEL"):newName.Trim().ToUpperInvariant();
            string id=EmberdeepGymEdit.IdFor(name);
            if(id.Length==0){Say("The name needs letters or digits.",true);return;}
            foreach(var l in EmberdeepLevelTools.AllLevels())if(l.Id==id){Say($"A level with id {id} exists already ({AssetDatabase.GetAssetPath(l)}).",true);return;}
            var made=EmberdeepLevelTools.Create(EmberdeepGymEdit.FileNameFor(id),id,from);
            made.NameEn=name;if(from){made.NameZh="";}
            EmberdeepLevelTools.Save(made);newName="";
            Select(made);Say($"Made {AssetDatabase.GetAssetPath(made)}. It is not in the order yet (Order tab).");
        }

        // ---- Stats --------------------------------------------------------------------------------------------------
        void DrawStats()
        {
            var s=EmberdeepGymEdit.Count(asset);int v=preview!=null?preview.Vertices:0;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label($"Trees {s.Trees} ({s.TreeFires} alight)   Grass {s.Grass} ({s.GrassFires} alight)   Cabins {s.Cabins}   Sheep {s.Sheep}   Burn limit {asset.BurnLimit}",EditorStyles.miniLabel);
            var verts=new GUIContent($"Field {asset.Columns} x {asset.FieldLines} ({s.FieldTiles} tiles)   Border {s.BorderTiles}   Heights {s.MinHeight:+0;-0;0}..{s.MaxHeight:+0;-0;0}   Tile mesh {(v>0?(v/1000f).ToString("0.0")+"k":"?")} / {EmberdeepGymEdit.VertexBudget/1000}k verts",
                "Tile mesh: vertices of the board's hex tiles and tile props (EmberdeepHexTileView), budget 30k");
            GUILayout.Label(verts,v>EmberdeepGymEdit.VertexBudget?Styles.MiniWarn:EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }

        static class Styles
        {
            public static GUIStyle Title,ListItem,MiniWarn,Swatch,Big,Wrap,Mono,ProblemError,ProblemWarn;
            public static void Init()
            {
                if(Title!=null)return;
                Title=new GUIStyle(EditorStyles.boldLabel){fontSize=15};
                ListItem=new GUIStyle(EditorStyles.toolbarButton){alignment=TextAnchor.MiddleLeft,fixedHeight=20};
                MiniWarn=new GUIStyle(EditorStyles.miniLabel){normal={textColor=new Color(1,.55f,.2f)}};
                Swatch=new GUIStyle(EditorStyles.miniButton){fixedHeight=36,wordWrap=true,alignment=TextAnchor.MiddleCenter,fontSize=10};
                Big=new GUIStyle(EditorStyles.boldLabel){fontSize=13,wordWrap=true};
                Wrap=new GUIStyle(EditorStyles.label){wordWrap=true};
                Mono=new GUIStyle(EditorStyles.textArea){font=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Courier New"},12),wordWrap=false};
                ProblemError=new GUIStyle(EditorStyles.label){wordWrap=true,normal={textColor=new Color(1,.42f,.38f)},hover={textColor=Color.white}};
                ProblemWarn=new GUIStyle(EditorStyles.label){wordWrap=true,normal={textColor=new Color(1,.78f,.35f)},hover={textColor=Color.white}};
            }
        }
    }
}
