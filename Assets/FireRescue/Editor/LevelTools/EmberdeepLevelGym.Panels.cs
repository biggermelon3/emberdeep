using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace FireRescue
{
    // The gym's panels: Paint (tools, palette, overlays), Settings (every field of the level), Test (Validate, Measure par,
    // the fire preview, Play this level) and Order (the campaign as a reorderable list with its checks).
    public sealed partial class EmberdeepLevelGym
    {
        // ---- Paint --------------------------------------------------------------------------------------------------
        static readonly (GymTool tool,string name,string key,string tip)[] Tools=
        {
            (GymTool.Paint,"Paint","P","Click or drag to lay the brush on each tile"),
            (GymTool.Fill,"Fill","G","Fill the connected tiles like the one clicked (or the connected empty spots)"),
            (GymTool.Rectangle,"Rectangle","R","Drag a column x row rectangle"),
            (GymTool.Height,"Height","H","Click +1 step, Shift+click -1 (Ctrl+scroll works with any tool)"),
            (GymTool.Select,"Select","V","Drag a region, Ctrl+C to copy it, Ctrl+V to paste at the mouse"),
        };
        static readonly (GymBrush brush,string key)[] FieldBrushes={(GymBrush.Tree,"1"),(GymBrush.TreeOnFire,"2"),(GymBrush.Grass,"3"),(GymBrush.GrassOnFire,"4"),(GymBrush.Clearing,"5"),(GymBrush.Cabin,"6"),(GymBrush.Rock,"7"),(GymBrush.River,"8"),(GymBrush.Lawn,"9")};
        static readonly (GymBrush brush,string key)[] BorderBrushes={(GymBrush.BorderLawn,"⇧9"),(GymBrush.BorderRock,"⇧7"),(GymBrush.BorderRiver,"⇧8")};
        static readonly (GymBrush brush,string key)[] EraseBrushes={(GymBrush.EraseToLawn,"X"),(GymBrush.Remove,"⇧X")};
        static readonly (GymBrush brush,string key)[] ObjectBrushes={(GymBrush.SheepHome,"S"),(GymBrush.CabinSpot,"C"),(GymBrush.TowerHint,"T"),(GymBrush.CabinTurn,"E")};

        void DrawPaint()
        {
            if(!EditorApplication.isPlaying && !EmberdeepGymPreview.SceneOpen)
            {
                EditorGUILayout.HelpBox("Painting happens on the gym scene's board.",MessageType.Info);
                if(GUILayout.Button("Open the gym scene",GUILayout.Height(28))){EmberdeepGymPreview.OpenScene();RebuildSoon(true);FrameIfNew();}
            }
            if(EditorApplication.isPlaying && !EmberdeepGymPlay.Playing(asset))EditorGUILayout.HelpBox("In Play, the gym paints on this level only while it is the one being played (Test > Play this level).",MessageType.Info);
            GUILayout.Label("Tool",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            foreach(var t in Tools)
                if(GUILayout.Toggle(tool==t.tool,new GUIContent(t.name+"  "+t.key,t.tip),EditorStyles.miniButton,GUILayout.Height(24)) && tool!=t.tool)Pick(t.tool);
            EditorGUILayout.EndHorizontal();
            if(tool==GymTool.Height)EditorGUILayout.HelpBox("Height: click a tile for one step up, Shift+click for one down; drag to step a run of tiles once each. Steps are "+(EmberdeepHexBoard.Step*FireMiniature.Scale*1000).ToString("0")+" mm. Behind the field the border is capped, and a river's own height is ignored (one water level per river).",MessageType.None);
            if(tool==GymTool.Select)EditorGUILayout.HelpBox(selection.HasValue?$"Region {selection.Value.width} x {selection.Value.height} selected. Ctrl+C in the Scene view copies it.":"Drag over tiles in the Scene view to select a region.",MessageType.None);
            if(clip!=null)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label($"Clipboard: {clip.TileCount} tiles in {clip.Count} spots. Ctrl+V pastes at the mouse (hold Ctrl to see where).",EditorStyles.miniLabel);
                if(GUILayout.Button("Clear",EditorStyles.miniButton,GUILayout.Width(44)))clip=null;
                EditorGUILayout.EndHorizontal();
            }
            using(new EditorGUI.DisabledScope(tool==GymTool.Height || tool==GymTool.Select))
            {
                Palette("Field tiles (the play area: any tile; green safe, red in the way)",FieldBrushes,3);
                Palette("Border tiles (scenery, never burn)",BorderBrushes,3);
                Palette("Erase (existing tiles)",EraseBrushes,2);
                Palette("Objects (click to add, click again to remove; E turns a cabin)",ObjectBrushes,2);
            }
            if(EmberdeepGymEdit.IsObjectBrush(brush) && tool==GymTool.Paint)EditorGUILayout.HelpBox(ObjectHelp(brush),MessageType.None);
            GUILayout.Space(6);
            GUILayout.Label("Board",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(EditorApplication.isPlaying && !EmberdeepGymPlay.Playing(asset)))
            {
                if(GUILayout.Button(new GUIContent("Auto border","Lay the border the code levels' rules give for this field and these homes: lawn, rocks by hash, the side river (Settings > Board), rivers carried to the edge, the jagged outline. Field tiles stay; border heights go to 0."))){EmberdeepGymEdit.AutoBorder(asset);editVersion++;Edited(false);}
                if(GUILayout.Button(new GUIContent("Auto heights","Every tile's height by the code levels' rules: seeded noise in the field (one step at most), a bowl round it in the border"))){EmberdeepGymEdit.AutoHeights(asset);editVersion++;Edited(false);}
            }
            EditorGUILayout.EndHorizontal();
            GUILayout.Label("Show on the board",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            showLattice=GUILayout.Toggle(showLattice,new GUIContent("Field lattice","Gold outlines: the spots that may hold field tiles"),EditorStyles.miniButtonLeft);
            showHeights=GUILayout.Toggle(showHeights,new GUIContent("Heights","Each tile's height steps"),EditorStyles.miniButtonMid);
            showObjects=GUILayout.Toggle(showObjects,new GUIContent("Objects","Sheep homes, cabin spots, tower and dig hints"),EditorStyles.miniButtonMid);
            showFireOnBoard=GUILayout.Toggle(showFireOnBoard,new GUIContent("Fire preview","The fire preview's tint (Test tab)"),EditorStyles.miniButtonRight);
            if(GUI.changed)SceneView.RepaintAll();
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4);
            EditorGUILayout.HelpBox("In the Scene view: left-click or drag to paint, Alt+drag to orbit, right-drag to look, scroll to zoom, Ctrl+scroll to raise or lower the tile under the mouse, Ctrl+Z to undo. The hotkeys work while the mouse is over the Scene view (Edit > Shortcuts > Emberdeep Level Gym rebinds them).",MessageType.None);
        }
        void Palette(string title,(GymBrush brush,string key)[] brushes,int perRow)
        {
            if(title!=null)GUILayout.Label(title,EditorStyles.miniBoldLabel);
            for(int i=0;i<brushes.Length;i+=perRow)
            {
                EditorGUILayout.BeginHorizontal();
                for(int k=i;k<i+perRow;k++)
                {
                    if(k>=brushes.Length)continue;
                    var (b,key)=brushes[k];
                    float cell=Mathf.Max(60,(position.width-190-30-(perRow-1)*4)/perRow);
                    var r=GUILayoutUtility.GetRect(new GUIContent(BrushName(b)),Styles.Swatch,GUILayout.Width(cell));
                    bool on=brush==b && tool!=GymTool.Height && tool!=GymTool.Select;
                    if(GUI.Toggle(r,on,new GUIContent("   "+BrushName(b)+"\n   "+key,BrushName(b)+" ("+key+")"),Styles.Swatch) && !on)Pick(b);
                    EditorGUI.DrawRect(new Rect(r.x+4,r.y+5,9,r.height-10),BrushColor(b));
                    if(on){var line=new Rect(r.x+1,r.yMax-3,r.width-2,2);EditorGUI.DrawRect(line,new Color(1,.8f,.2f));}
                }
                EditorGUILayout.EndHorizontal();
            }
        }
        static string ObjectHelp(GymBrush b)=>b switch
        {
            GymBrush.SheepHome=>"Sheep homes snap to the lanes between columns, on the sheep lines behind the field (shown as dots). Ctrl+click places one freely (the map text then leaves it out). Each home is one sheep.",
            GymBrush.CabinSpot=>"A cabin off the tile grid (after the field's cabin tiles). Keep it .55+ from trunks and on the board. E turns it.",
            GymBrush.CabinTurn=>"Turn a cabin (a cabin tile or a cabin spot): click turns it one hex side (60°) clockwise, Shift+click back, Ctrl+click half a side (30°). Drag from a cabin to aim its door at the mouse (30° steps; hold Ctrl for free). Shift+scroll over a cabin turns it 30° with any tool. 0° = the door toward the player; the arrows show each door. Looks only: the fire, the water and the towers never read it. Exact values: Settings > Cabins.",
            GymBrush.TowerHint=>"Tower hints: one tile per tower, where a reasonable player sets it in Plan (the bot plays there; the tower stands in the tile's middle). Any tile with no tree, cabin or water takes a tower: a clearing, grass, lawn or rock in the field, or a border lawn or rock tile within two rings of the field (not the front apron, not on rim decor). Paint a clearing or lawn where a pocket needs one. Adding or removing one sets the level's tower count.",
            _=>b.ToString(),
        };

        // ---- Settings -----------------------------------------------------------------------------------------------
        SerializedObject serialized;
        [SerializeField] bool foldIdentity=true, foldBoard=true, foldFire=true, foldPieces=true, foldTime=true, foldStars=true, foldRewards=true, foldMap, foldCabins=true;
        [System.NonSerialized] string mapExport;string mapImport="";int importRiverSide;
        static readonly string[] RiverSides={"Left","None","Right"};

        void DrawSettings()
        {
            if(serialized==null || serialized.targetObject!=asset)serialized=new SerializedObject(asset);
            serialized.Update();
            EditorGUI.BeginChangeCheck();
            foldIdentity=EditorGUILayout.BeginFoldoutHeaderGroup(foldIdentity,"Identity");
            if(foldIdentity)
            {
                var id=serialized.FindProperty("Id");
                EditorGUILayout.DelayedTextField(id,new GUIContent("Id","Stable key: the campaign save keeps stars and sheep by it. Never rename a shipped id."));
                if(EmberdeepGymEdit.SlotOf(Order,asset)>=0)EditorGUILayout.LabelField(" ","Shipped levels keep their id (the save is by id).",EditorStyles.miniLabel);
                var nameEn=serialized.FindProperty("NameEn");
                string en=EditorGUILayout.DelayedTextField(new GUIContent("Name (English)","CAPS: the text pass matches it"),nameEn.stringValue);
                if(en!=nameEn.stringValue)nameEn.stringValue=en.ToUpperInvariant();
                EditorGUILayout.DelayedTextField(serialized.FindProperty("NameZh"),new GUIContent("Name (zh-Hans)","Optional. New hanzi need a Translations.tsv row and the font rebuilt (LevelData.md)"));
                string missing=asset.MissingGlyphs(ZhFont);
                if(missing.Length>0)EditorGUILayout.HelpBox($"The title face (ZCOOL XiaoWei) has no glyph for: {missing}\nAdd a  NAME<TAB>中文  row to Assets/FireRescue/Localization/Translations.tsv, rebuild the string tables and the font cut (Docs/Emberdeep/LevelData.md, Localization). Until then they show in Noto Serif SC.",MessageType.Warning);
                var chip=serialized.FindProperty("ChipEn");
                string ch=EditorGUILayout.DelayedTextField(new GUIContent("Card chip (English)","One CAPS word on the level card"),chip.stringValue);
                if(ch!=chip.stringValue)chip.stringValue=ch.ToUpperInvariant();
                EditorGUILayout.DelayedTextField(serialized.FindProperty("ChipZh"),new GUIContent("Card chip (zh-Hans)","Optional. A chip's zh renames that word everywhere (TOWER, PUMP and FAN label upgrades too)"));
                EditorGUILayout.PropertyField(serialized.FindProperty("ChipIcon"),new GUIContent("Card chip icon"));
                EditorGUILayout.PropertyField(serialized.FindProperty("Lesson"),new GUIContent("Lesson","What the level teaches. Palm: no pieces, the palm demo. Tower / Wind / Fan: the Plan spirit's topic. The order checks read it."));
                EditorGUILayout.PropertyField(serialized.FindProperty("Notes"));
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldBoard=EditorGUILayout.BeginFoldoutHeaderGroup(foldBoard,"Board");
            if(foldBoard)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PrefixLabel(new GUIContent("Field lattice","Columns (max 8) x field lines (half-rows, max 7): the core field (gold), which centres the board and sets the sheep lanes. Play tiles may also go outside it. Grows or shrinks on the right and at the back; the board recentres by half a column per column."));
                resizeColumns=resizeColumns>0?resizeColumns:asset.Columns;resizeLines=resizeLines>0?resizeLines:asset.FieldLines;
                resizeColumns=EditorGUILayout.IntField(resizeColumns,GUILayout.Width(36));GUILayout.Label("x",GUILayout.Width(10));
                resizeLines=EditorGUILayout.IntField(resizeLines,GUILayout.Width(36));
                using(new EditorGUI.DisabledScope(resizeColumns==asset.Columns && resizeLines==asset.FieldLines))
                    if(GUILayout.Button("Resize",EditorStyles.miniButton,GUILayout.Width(56)))
                    {
                        if(EmberdeepGymEdit.ResizeField(asset,resizeColumns,resizeLines)){editVersion++;Edited(false);}
                        resizeColumns=resizeLines=0;GUI.FocusControl(null);
                    }
                EditorGUILayout.EndHorizontal();
                if(resizeColumns!=asset.Columns || resizeLines!=asset.FieldLines)EditorGUILayout.LabelField(" ",$"now {asset.Columns} x {asset.FieldLines}; tiles keep their spots, the board recentres",EditorStyles.miniLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(serialized.FindProperty("Seed"),new GUIContent("Seed","Decor (rim growth, tile props) and the Auto heights noise"));
                if(GUILayout.Button(new GUIContent("New","A random seed: new tile props (and new Auto heights)"),EditorStyles.miniButton,GUILayout.Width(40)))serialized.FindProperty("Seed").intValue=Random.Range(1,65535);
                EditorGUILayout.EndHorizontal();
                var side=serialized.FindProperty("AutoRiverSide");
                EditorGUI.BeginChangeCheck();int sideShown=EditorGUILayout.Popup(new GUIContent("Auto border river","Auto border lays a river down this side of the border"),Mathf.Clamp(side.intValue+1,0,2),RiverSides)-1;
                if(EditorGUI.EndChangeCheck())side.intValue=sideShown;
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldFire=EditorGUILayout.BeginFoldoutHeaderGroup(foldFire,"Fire and wind");
            if(foldFire)
            {
                var catchP=serialized.FindProperty("TreeCatch");
                EditorGUI.BeginChangeCheck();int catchShown=EditorGUILayout.IntField(new GUIContent("Tree catch (s)","Seconds between tree catches over the whole board (whole seconds: grass catches on the half second)"),Mathf.RoundToInt(catchP.floatValue));
                if(EditorGUI.EndChangeCheck())catchP.floatValue=Mathf.Max(1,catchShown);
                EditorGUILayout.PropertyField(serialized.FindProperty("TreeBurn"),new GUIContent("Tree burn (s)","Seconds a tree burns before it chars"));
                EditorGUILayout.PropertyField(serialized.FindProperty("StartHeat"),new GUIContent("Start heat","Heat of a starting fire (the water it takes)"));
                EditorGUILayout.PropertyField(serialized.FindProperty("BurnLimit"),new GUIContent("Burn limit","Burnt trees that lose the level"));
                var wind=serialized.FindProperty("Wind");
                var deg=wind.FindPropertyRelative("Degrees");var str=wind.FindPropertyRelative("Strength");
                Slider(deg,new GUIContent("Wind blows toward (°)","0 away from the player, 90 right, 180 toward the player, 270 left"),0,359);
                EditorGUILayout.LabelField(" ",Compass(deg.floatValue),EditorStyles.miniLabel);
                Slider(str,new GUIContent("Wind strength","0 calm (no weathervane) .. 1 a gale"),0,1);
                var at=wind.FindPropertyRelative("ShiftAt");
                EditorGUI.BeginChangeCheck();bool shifts=EditorGUILayout.Toggle(new GUIContent("Wind shifts","The wind turns once during the fight"),at.floatValue>0);
                if(EditorGUI.EndChangeCheck())at.floatValue=shifts?30.25f:0;
                if(shifts)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(at,new GUIContent("At (fight s)","Keep it off whole and half seconds (e.g. 30.25)"));
                    Slider(wind.FindPropertyRelative("ShiftDegrees"),new GUIContent("Then toward (°)"),0,359);
                    Slider(wind.FindPropertyRelative("ShiftStrength"),new GUIContent("Then strength"),0,1);
                    EditorGUI.indentLevel--;
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldPieces=EditorGUILayout.BeginFoldoutHeaderGroup(foldPieces,"Pieces and hints");
            if(foldPieces)
            {
                EditorGUILayout.PropertyField(serialized.FindProperty("Towers"),new GUIContent("Towers","Towers in the tray; one tower hint each (paint them with T)"));
                EditorGUILayout.PropertyField(serialized.FindProperty("Fan"),new GUIContent("Rain Fan","The fan is on (the fan lesson's level and every one after it)"));
                EditorGUILayout.LabelField(new GUIContent("Hints","Paint them in the Scene view: T tower hint (a tile with no tree, cabin or water)"),new GUIContent($"{asset.TowerHints.Count} tower hint{(asset.TowerHints.Count==1?"":"s")}"));
                EditorGUILayout.BeginHorizontal();GUILayout.Space(EditorGUIUtility.labelWidth);
                if(GUILayout.Button("Clear tower hints",EditorStyles.miniButton)){serialized.FindProperty("TowerHints").ClearArray();serialized.FindProperty("Towers").intValue=0;}
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldTime=EditorGUILayout.BeginFoldoutHeaderGroup(foldTime,"Time of day");
            if(foldTime)
            {
                var hour=serialized.FindProperty("Hour");float schedule=EmberdeepTimeOfDay.StageHours[Mathf.Clamp(Slot,0,EmberdeepTimeOfDay.StageHours.Length-1)];
                EditorGUI.BeginChangeCheck();bool own=EditorGUILayout.Toggle(new GUIContent("Own hour","Off: the default schedule by campaign slot ("+schedule.ToString("0.0")+" h at slot "+(Slot+1)+")"),hour.floatValue>=0);
                if(EditorGUI.EndChangeCheck())hour.floatValue=own?schedule:-1;
                if(own)Slider(hour,new GUIContent("Hour","7.5 morning .. 19.4 dusk; the gym's sun shows it"),EmberdeepTimeOfDay.Keys[0].Hour,EmberdeepTimeOfDay.Keys[EmberdeepTimeOfDay.Keys.Length-1].Hour,10);
                float shown=own?hour.floatValue:schedule;
                EditorGUILayout.LabelField(" ",$"{EmberdeepTimeOfDay.PeriodAt(shown)}  ({shown:0.0} h)",EditorStyles.miniLabel);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldStars=EditorGUILayout.BeginFoldoutHeaderGroup(foldStars,"Stars");
            if(foldStars)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(serialized.FindProperty("Par"),new GUIContent("Par (s)","Star 3: cleared within par with every cabin standing. Measure par (Test) gives it by the LV2 rule."));
                if(GUILayout.Button("Measure…",EditorStyles.miniButton,GUILayout.Width(70)))tab=Tab.Test;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.PropertyField(serialized.FindProperty("Star2MaxBurnt"),new GUIContent("Star 2: max burnt","Star 2 needs at most this many trees burnt (0 on every shipped level)"));
                EditorGUILayout.PropertyField(serialized.FindProperty("MinSheep"),new GUIContent("Star 3: min sheep","Star 3 also needs this many sheep alive at the clear (0: off)"));
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldRewards=EditorGUILayout.BeginFoldoutHeaderGroup(foldRewards,"Rewards");
            if(foldRewards)
            {
                Coins(serialized.FindProperty("ClearCoins"),"Clear coins",25*Mathf.Max(1,Slot));
                Coins(serialized.FindProperty("SheepCoins"),"Coins per sheep",10);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
            bool changed=EditorGUI.EndChangeCheck();
            if(changed && serialized.ApplyModifiedProperties()){asset.Invalidate();editVersion++;Edited(false);}

            // Outside the SerializedObject block: EmberdeepGymEdit writes the asset (with Undo) and the next draw reads it back.
            foldCabins=EditorGUILayout.BeginFoldoutHeaderGroup(foldCabins,"Cabins (facing)");
            if(foldCabins)DrawCabins();
            EditorGUILayout.EndFoldoutHeaderGroup();

            foldMap=EditorGUILayout.BeginFoldoutHeaderGroup(foldMap,"Map text (import / export)");
            if(foldMap)DrawMapText();
            EditorGUILayout.EndFoldoutHeaderGroup();
        }
        int resizeColumns,resizeLines;
        // Every cabin in the game's order with its facing (degrees clockwise from above, 0: the door toward the player): a
        // typed value, or a hex side back / on. Writes only when the designer changes one.
        void DrawCabins()
        {
            var cabins=EmberdeepGymEdit.Cabins(asset);
            if(cabins.Count==0){EditorGUILayout.LabelField(" ","No cabins: paint cabin tiles (6) or place cabin spots (C).",EditorStyles.miniLabel);return;}
            EmberdeepGymEdit.GymCabin? edit=null;float to=0;
            for(int i=0;i<cabins.Count;i++)
            {
                var c=cabins[i];float yaw=EmberdeepGymEdit.YawOf(asset,c);
                string where=c.Spot?$"spot {c.Index+1}":$"tile ({asset.Tiles[c.Index].Column},{asset.Tiles[c.Index].Row})";
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                float typed=EditorGUILayout.DelayedFloatField(new GUIContent($"Cabin {i+1}  {where}","Facing in degrees, clockwise seen from above; 0: the door toward the player. Looks only. In the Scene view: E (Turn cabin), or Shift+scroll over the cabin."),yaw);
                if(EditorGUI.EndChangeCheck()){edit=c;to=typed;}
                if(GUILayout.Button(new GUIContent("↺","Turn back one hex side (60°)"),EditorStyles.miniButtonLeft,GUILayout.Width(26))){edit=c;to=yaw-EmberdeepGymEdit.TurnStep;}
                if(GUILayout.Button(new GUIContent("↻","Turn one hex side (60°) clockwise"),EditorStyles.miniButtonMid,GUILayout.Width(26))){edit=c;to=yaw+EmberdeepGymEdit.TurnStep;}
                if(GUILayout.Button(new GUIContent("Find","Frame it in the Scene view"),EditorStyles.miniButtonRight,GUILayout.Width(40)))Focus(new GymProblem("cabin "+(i+1),false,null,c.At));
                EditorGUILayout.EndHorizontal();
            }
            if(edit.HasValue && EmberdeepGymEdit.SetCabinYaw(asset,edit.Value,to)){editVersion++;Edited(false);}
        }
        // A slider that writes only when the designer moves it: drawing a level never clamps or rounds its value.
        static void Slider(SerializedProperty p,GUIContent label,float min,float max,float steps=0)
        {
            EditorGUI.BeginChangeCheck();float v=EditorGUILayout.Slider(label,p.floatValue,min,max);
            if(EditorGUI.EndChangeCheck())p.floatValue=steps>0?Mathf.Round(v*steps)/steps:v;
        }
        static string Compass(float degrees)
        {
            string[] names={"away from the player","away and right","right","toward the player, right","toward the player","toward the player, left","left","away and left"};
            return "blows "+names[Mathf.RoundToInt(Mathf.Repeat(degrees,360)/45)%8];
        }
        void Coins(SerializedProperty p,string label,int example)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();bool own=EditorGUILayout.Toggle(new GUIContent(label,"Off: by campaign position (the code levels' curve)"),p.intValue>=0,GUILayout.ExpandWidth(false));
            if(EditorGUI.EndChangeCheck())p.intValue=own?example:-1;
            if(own)
            {
                EditorGUI.BeginChangeCheck();int v=EditorGUILayout.IntField(p.intValue,GUILayout.Width(60));
                if(EditorGUI.EndChangeCheck())p.intValue=Mathf.Max(0,v);
            }
            else GUILayout.Label("by position",EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }
        void DrawMapText()
        {
            EditorGUILayout.HelpBox("Map text is the field and the sheep homes in the EmberdeepLevels.cs key (T F g G . H ^ ~ , and S). Border tiles, heights, cabin spots and the seed are not in it.",MessageType.None);
            if(GUILayout.Button("Export the field as map text"))
            {
                try{var lines=asset.MapText(out var losses);mapExport=string.Join("\n",lines)+(losses.Count>0?"\n\n(left out: "+string.Join("; ",losses)+")":"");}
                catch(System.Exception e){mapExport="(cannot export: "+e.Message+")";}
            }
            if(!string.IsNullOrEmpty(mapExport))EditorGUILayout.TextArea(mapExport,Styles.Mono,GUILayout.MinHeight(110));
            GUILayout.Label("Import (replaces the field, the homes, the border and the heights)",EditorStyles.miniBoldLabel);
            mapImport=EditorGUILayout.TextArea(mapImport,Styles.Mono,GUILayout.MinHeight(110));
            EditorGUILayout.BeginHorizontal();
            importRiverSide=EditorGUILayout.Popup("Border river",importRiverSide+1,RiverSides)-1;
            using(new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(mapImport)))
                if(GUILayout.Button("Import",GUILayout.Width(70)) && EditorUtility.DisplayDialog("Import map text","Replace "+asset.NameEn+"'s field, sheep homes, border and heights with this map? (Undo brings them back.)","Import","Cancel"))
                {
                    try{EmberdeepGymEdit.ImportMap(asset,mapImport,importRiverSide);editVersion++;Edited(false);Say("Imported the map.");}
                    catch(System.ArgumentException e){Say("Map text: "+e.Message,true);}
                }
            EditorGUILayout.EndHorizontal();
        }

        // ---- Test ---------------------------------------------------------------------------------------------------
        EmberdeepGymFire fire;float fireTime;bool firePlaying;float fireSpeed=4;double fireLast;[SerializeField] bool fireHints;
        EmberdeepLevelBot.ParMeasure parResult;EmberdeepLevelBot.Result parBot;[System.NonSerialized] string parError;float parSeconds;

        void DrawTest()
        {
            DrawSlot();
            GUILayout.Space(4);
            DrawProblems();
            GUILayout.Space(8);
            DrawMeasure();
            GUILayout.Space(8);
            DrawFirePreview();
            GUILayout.Space(8);
            DrawPlay();
        }
        void DrawSlot()
        {
            int own=EmberdeepGymEdit.SlotOf(Order,asset);int count=Order?Order.Levels.Count:0;
            EditorGUILayout.BeginHorizontal();
            int shown=EditorGUILayout.IntField(new GUIContent("Plays at slot","The campaign slot Measure par, the fire preview and Play this level use: the coins the bot has, rewards by position, the default hour. Its own slot in the order by default."),Slot+1)-1;
            if(shown!=Slot){slotOverride=Mathf.Clamp(shown,0,Mathf.Max(0,count-1));problemsDue=true;RebuildSoon(true);}
            using(new EditorGUI.DisabledScope(slotOverride<0))
                if(GUILayout.Button(own>=0?"Its own ("+(own+1)+")":"Reset",EditorStyles.miniButton,GUILayout.Width(90))){slotOverride=-1;problemsDue=true;RebuildSoon(true);}
            EditorGUILayout.EndHorizontal();
            if(own<0)EditorGUILayout.LabelField(" ","not in the order: add it in the Order tab",EditorStyles.wordWrappedMiniLabel);
        }
        void DrawProblems()
        {
            GUILayout.Label("Validate",EditorStyles.boldLabel);
            if(problems==null){GUILayout.Label("checking…");return;}
            if(problems.Count==0){EditorGUILayout.HelpBox("No problems: the level lays out, its hints are legal and it fits the budget.",MessageType.Info);return;}
            foreach(var p in problems)
            {
                bool where=p.Spot.HasValue || p.Point.HasValue;
                var content=new GUIContent((p.Error?"✖ ":"⚠ ")+p.Message+(where?"   (show)":""),where?"Frame it in the Scene view":null);
                if(GUILayout.Button(content,p.Error?Styles.ProblemError:Styles.ProblemWarn) && where)Focus(p);
            }
        }
        void DrawMeasure()
        {
            GUILayout.Label("Measure par (the bot, LV2 rule)",EditorStyles.boldLabel);
            if(GUILayout.Button(new GUIContent("Measure par","The plain bot, nine players and both water paths at this slot (~40 bot runs)"),GUILayout.Height(26)))MeasurePar();
            GUILayout.Label("Re-bot after every board change: the fire is knife-edged.",EditorStyles.wordWrappedMiniLabel);
            if(!string.IsNullOrEmpty(parError))EditorGUILayout.HelpBox(parError,MessageType.Warning);
            if(parResult==null)return;
            var m=parResult;
            string Spread(EmberdeepLevelBot.Spread s)=>float.IsPositiveInfinity(s.Median)?"lost":$"median {s.Median:0.0} s  ({F(s.Min)}–{F(s.Max)})  cleared {s.Cleared}/{s.Runs}";
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if(parBot!=null)GUILayout.Label($"Plain bot: {(parBot.Cleared?"cleared":parBot.Phase.ToString().ToLowerInvariant())} in {parBot.Seconds:0.0} s, {parBot.Stars} stars, burnt {parBot.Burnt}/{parBot.Limit}, sheep lost {parBot.SheepLost} of {parBot.SheepTotal}, cabins {parBot.CabinsSaved}/{parBot.CabinsTotal}, catches {parBot.Catches}, towers rained {parBot.TowersRained}",Styles.Wrap);
            GUILayout.Label($"Nine players: {Spread(m.Plain)}",Styles.Wrap);
            GUILayout.Label($"Pump only (L{m.PathLevel}): {Spread(m.Pump)}",Styles.Wrap);
            GUILayout.Label($"Refill only (L{m.PathLevel}): {Spread(m.Refill)}{(m.PathLevel==0?"  (not part of the rule before refill level 1)":"")}",Styles.Wrap);
            bool all=!float.IsPositiveInfinity(m.Plain.Max) && m.Plain.Max<=m.Par;
            GUILayout.Label($"Suggested par {F(m.Par)} s   (now {asset.Par:0} s)   all nine within it: {(all?"yes":"no")}   ·   measured in {parSeconds:0.0} s",Styles.Big);
            GUILayout.Label("Rule: the largest of ceil5(1.5 x nine-player median), ceil5(1.15 x pump-only median), ceil5(1.15 x refill-only median) from refill level 1, ceil5(slowest player).",EditorStyles.wordWrappedMiniLabel);
            using(new EditorGUI.DisabledScope(float.IsPositiveInfinity(m.Par) || Mathf.Approximately(m.Par,asset.Par)))
                if(GUILayout.Button($"Apply par {F(m.Par)}")){Undo.RecordObject(asset,"Gym apply par");asset.Par=m.Par;asset.Invalidate();EditorUtility.SetDirty(asset);editVersion++;Edited(false);}
            EditorGUILayout.EndVertical();
        }
        static string F(float v)=>float.IsPositiveInfinity(v)?"lost":v.ToString("0.0");
        void MeasurePar()
        {
            parError=null;parResult=null;parBot=null;
            try{_=asset.ToLevel().Trees;}catch(System.ArgumentException e){parError=e.Message;return;}
            var clock=System.Diagnostics.Stopwatch.StartNew();
            try
            {
                EditorUtility.DisplayProgressBar("Measure par: "+asset.NameEn,"The plain bot…",.05f);
                parBot=EmberdeepLevelTools.PlayBot(asset,null,Slot);
                EditorUtility.DisplayProgressBar("Measure par: "+asset.NameEn,"The campaign's coins before each level…",.15f);
                var coins=EmberdeepLevelBot.CampaignCoins();
                EditorUtility.DisplayProgressBar("Measure par: "+asset.NameEn,"Nine players and both water paths (~40 bot runs)…",.3f);
                parResult=EmberdeepLevelTools.MeasurePar(asset,Slot,coins);
            }
            catch(System.Exception e){parError="Measure par failed: "+e.Message;Debug.LogException(e);}
            finally{EditorUtility.ClearProgressBar();}
            parSeconds=(float)clock.Elapsed.TotalSeconds;
        }
        void DrawFirePreview()
        {
            GUILayout.Label("Fire preview (nobody playing)",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button(new GUIContent(fire==null?"Run the fire":"Run again","The level's fire run headless from the bell, the burn limit lifted so the whole spread shows; tiles are tinted on the board by when they catch"),GUILayout.Height(26)))
            {
                fire=EmberdeepGymFire.Simulate(asset,Slot,fireHints);fireTime=0;firePlaying=fire.Error==null;fireLast=EditorApplication.timeSinceStartup;showFireOnBoard=true;
                SceneView.RepaintAll();
            }
            fireHints=GUILayout.Toggle(fireHints,new GUIContent("With the hint pieces","Set the Plan hint pieces first (towers on their hints), as the bot does"),GUILayout.ExpandWidth(false));
            if(fire!=null && GUILayout.Button("Clear",EditorStyles.miniButton,GUILayout.Width(44))){fire=null;SceneView.RepaintAll();}
            EditorGUILayout.EndHorizontal();
            if(fire==null)return;
            if(fire.Error!=null){EditorGUILayout.HelpBox(fire.Error,MessageType.Warning);return;}
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button(firePlaying?"❚❚":"▶",GUILayout.Width(30))){firePlaying=!firePlaying;fireLast=EditorApplication.timeSinceStartup;if(firePlaying && fireTime>=fire.End)fireTime=0;}
            float t=EditorGUILayout.Slider(fireTime,0,Mathf.Max(1,fire.End));
            if(!Mathf.Approximately(t,fireTime)){fireTime=t;firePlaying=false;SceneView.RepaintAll();}
            fireSpeed=EditorGUILayout.Popup((int)Mathf.Log(fireSpeed,2),new[]{"1x","2x","4x","8x","16x"},GUILayout.Width(48)) switch{0=>1,1=>2,2=>4,3=>8,_=>16};
            EditorGUILayout.EndHorizontal();
            var r=GUILayoutUtility.GetRect(10,12,GUILayout.ExpandWidth(true));
            if(Event.current.type==EventType.Repaint)
            {
                float span=Mathf.Max(1,fire.End);float x0=r.x+34,w=r.width-34-56;
                EditorGUI.DrawRect(new Rect(x0,r.y+5,w,2),new Color(.4f,.4f,.4f));
                foreach(var c in fire.Catches)EditorGUI.DrawRect(new Rect(x0+w*c/span-1,r.y+1,2,10),new Color(1,.55f,.15f));
                if(fire.LimitAt>=0)EditorGUI.DrawRect(new Rect(x0+w*fire.LimitAt/span-1,r.y,3,12),new Color(.9f,.1f,.1f));
            }
            GUILayout.Label($"t {fireTime:0.0} s: {fire.BurningAt(fireTime)} burning, {fire.BurntTreesAt(fireTime)} trees burnt (limit {fire.BurnLimit})",EditorStyles.wordWrappedMiniLabel);
            GUILayout.Label($"First catch {(float.IsPositiveInfinity(fire.FirstCatch)?"none":fire.FirstCatch.ToString("0.0")+" s")}, last {fire.LastCatch:0.0} s; {fire.TreesCaught}/{fire.Trees} trees and {fire.GrassCaught}/{fire.GrassTiles} grass catch by {fire.End:0} s. "
                +(fire.LimitAt>=0?$"Unanswered, the level is lost at {fire.LimitAt:0.0} s (red tick).":"The burn limit is never reached."),Styles.Wrap);
            EditorGUILayout.BeginHorizontal();
            DrawKey(new Color(1,.95f,.35f),"catches early");DrawKey(new Color(.75f,.1f,.1f),"late");DrawKey(new Color(1,.35f,.05f),"burning now");DrawKey(new Color(.12f,.1f,.09f),"burnt");DrawKey(new Color(.3f,.8f,.4f),"never");
            EditorGUILayout.EndHorizontal();
        }
        static void DrawKey(Color c,string label)
        {
            var r=GUILayoutUtility.GetRect(12,12,GUILayout.Width(12));EditorGUI.DrawRect(new Rect(r.x,r.y+3,10,10),c);
            GUILayout.Label(label,EditorStyles.miniLabel,GUILayout.ExpandWidth(false));
        }
        void TickFire(double now)
        {
            if(fire==null || !firePlaying || fire.Error!=null){fireLast=now;return;}
            float dt=(float)(now-fireLast);fireLast=now;
            fireTime=Mathf.Min(fire.End,fireTime+dt*fireSpeed);
            if(fireTime>=fire.End)firePlaying=false;
            SceneView.RepaintAll();Repaint();
        }
        void DrawPlay()
        {
            GUILayout.Label("Play this level",EditorStyles.boldLabel);
            if(!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if(GUILayout.Button(new GUIContent($"▶  Play {asset.NameEn} (slot {Slot+1})","Saves the level, then Play opens the fireground straight into its Plan on the desktop path, at its own hour. Stop Play to come back to the gym."),GUILayout.Height(30)))
                {
                    if(!EmberdeepGymPlay.Play(asset,Slot,out string why))Say("Play this level: "+why,true);
                }
                EditorGUILayout.HelpBox("Desktop: the mouse aims the water, the bell (or the countdown) starts the fight. Edits made while it plays save to the asset; RESTART LEVEL builds them. The campaign saves to a scratch file while it plays.",MessageType.None);
                return;
            }
            if(EmberdeepGymPlay.Playing(asset))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button(new GUIContent("Restart level (with the edits)","The game's RESTART LEVEL on the level as it is now"),GUILayout.Height(28)))
                {if(!EmberdeepGymPlay.Restart(asset))Say("The level could not restart (does it lay out? Validate).",true);}
                if(GUILayout.Button("Stop",GUILayout.Width(60),GUILayout.Height(28)))EditorApplication.isPlaying=false;
                EditorGUILayout.EndHorizontal();
            }
            else EditorGUILayout.HelpBox("Play is on, but not for this level.",MessageType.None);
        }

        // ---- Order --------------------------------------------------------------------------------------------------
        ReorderableList orderList;SerializedObject orderSerialized;List<GymProblem> orderProblems;int orderProblemsVersion=-1;
        void DrawOrder()
        {
            var picked=(EmberdeepLevelOrder)EditorGUILayout.ObjectField(new GUIContent("Order","The campaign: Resources/EmberdeepLevelOrder is the one the game plays"),Order,typeof(EmberdeepLevelOrder),false);
            if(picked!=Order){order=picked;orderList=null;orderProblemsVersion=-1;}
            if(!Order){EditorGUILayout.HelpBox("No order asset.",MessageType.Warning);return;}
            if(orderSerialized==null || orderSerialized.targetObject!=Order){orderSerialized=new SerializedObject(Order);orderList=null;}
            orderSerialized.Update();
            if(orderList==null)
            {
                var levels=orderSerialized.FindProperty("Levels");
                orderList=new ReorderableList(orderSerialized,levels,true,true,true,true)
                {
                    drawHeaderCallback=r=>GUI.Label(r,"Levels in campaign order (drag to reorder). Position decides order, unlocks and the finale only."),
                    drawElementCallback=(r,i,active,focused)=>
                    {
                        var p=levels.GetArrayElementAtIndex(i);var l=p.objectReferenceValue as EmberdeepLevelAsset;
                        GUI.Label(new Rect(r.x,r.y+1,24,r.height),(i+1).ToString(),EditorStyles.boldLabel);
                        EditorGUI.PropertyField(new Rect(r.x+26,r.y+1,r.width-26-150,EditorGUIUtility.singleLineHeight),p,GUIContent.none);
                        if(l)GUI.Label(new Rect(r.xMax-146,r.y+1,146,r.height),$"{l.Lesson}  ·  par {l.Par:0}{(l.Towers>0?"  · "+l.Towers+"T":"")}{(l.Fan?"  · fan":"")}",EditorStyles.miniLabel);
                    },
                    onSelectCallback=list=>{var l=levels.GetArrayElementAtIndex(list.index).objectReferenceValue as EmberdeepLevelAsset;if(l)Select(l);},
                    onAddCallback=list=>
                    {
                        if(asset && !Order.Levels.Contains(asset)){levels.arraySize++;levels.GetArrayElementAtIndex(levels.arraySize-1).objectReferenceValue=asset;}
                        else{levels.arraySize++;levels.GetArrayElementAtIndex(levels.arraySize-1).objectReferenceValue=null;}
                    },
                };
            }
            EditorGUI.BeginChangeCheck();
            orderList.DoLayoutList();
            if(EditorGUI.EndChangeCheck() || orderSerialized.hasModifiedProperties){orderSerialized.ApplyModifiedProperties();EmberdeepLevels.Invalidate();orderProblemsVersion=-1;}
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(!asset || Order.Levels.Contains(asset)))
                if(GUILayout.Button(new GUIContent($"Add {(asset?asset.NameEn:"")} at the end","+ adds the selected level too")))
                {EmberdeepGymEdit.AddToOrder(Order,asset);orderSerialized.Update();orderProblemsVersion=-1;}
            using(new EditorGUI.DisabledScope(!EditorUtility.IsDirty(Order)))
                if(GUILayout.Button("Save order",GUILayout.Width(90))){EmberdeepLevelTools.Save(Order);Say("Saved the order.");}
            EditorGUILayout.EndHorizontal();
            if(orderProblems==null || orderProblemsVersion!=EmberdeepLevels.Version){orderProblems=EmberdeepGymEdit.OrderProblems(Order);orderProblemsVersion=EmberdeepLevels.Version;}
            GUILayout.Label("Order checks",EditorStyles.boldLabel);
            if(orderProblems.Count==0)EditorGUILayout.HelpBox("The order validates, and every level comes after the lesson that teaches what it uses.",MessageType.Info);
            foreach(var p in orderProblems)GUILayout.Label((p.Error?"✖ ":"⚠ ")+p.Message,p.Error?Styles.ProblemError:Styles.ProblemWarn);
        }

        // ---- Time of day in the gym ---------------------------------------------------------------------------------
        void ApplyHourPreview()
        {
            if(preview==null || !asset)return;
            float hour=asset.Hour>=0?asset.Hour:EmberdeepTimeOfDay.StageHours[Mathf.Clamp(Slot,0,EmberdeepTimeOfDay.StageHours.Length-1)];
            if(!Mathf.Approximately(hour,preview.Hour))preview.ApplyHour(hour);
        }
    }
}
