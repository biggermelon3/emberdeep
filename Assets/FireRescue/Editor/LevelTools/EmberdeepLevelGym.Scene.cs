using System.Collections.Generic;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace FireRescue
{
    // The gym's Scene view: hex-snapped painting on the board (click and drag, fill, rectangle, height steps, a region to
    // copy and paste), the objects (sheep homes, cabin spots, tower and dig hints), the overlays (the field's lattice,
    // heights, objects, problems, the fire preview) and a corner panel with the current tool, the hovered tile and the
    // hotkeys. In edit mode it paints on the gym scene's board; in Play, on the fireground's arena (the edit plays after a
    // RESTART LEVEL). Hotkeys are ShortcutManager shortcuts in the gym's own context (rebindable under Edit > Shortcuts >
    // Emberdeep Level Gym), active while painting with the mouse over a Scene view.
    public sealed partial class EmberdeepLevelGym
    {
        // ---- State --------------------------------------------------------------------------------------------------
        bool hovering;Vector2Int hover;Vector2 hoverPoint;
        bool stroking;int strokeGroup;readonly HashSet<Vector2Int> strokeSpots=new HashSet<Vector2Int>();Vector2Int strokeStart;bool strokeLower;
        EmberdeepGymEdit.Clip clip;Vector2Int? selectionA,selectionB;RectInt? selection;
        Vector2Int? focusSpot;Vector2? focusPoint;double focusUntil;
        List<Vector2Int> fillPreview;Vector2Int fillPreviewAt;int fillPreviewVersion=-1;int editVersion;
        // Turn cabin (E): the cabin pressed on, whether the press became a drag (aim) or stays a click (a step), the step.
        bool turning,turnDragged,turnBack,turnFine;EmberdeepGymEdit.GymCabin turnCabin;Vector2 turnDown;
        readonly int controlHint="EmberdeepLevelGym".GetHashCode();

        sealed class GymShortcuts : IShortcutContext
        {
            public bool active=>Instance && Instance.PaintingActive && EditorWindow.mouseOverWindow is SceneView;
        }
        readonly GymShortcuts shortcuts=new GymShortcuts();
        bool PaintingActive=>painting && asset && (EditorApplication.isPlaying?EmberdeepGymPlay.Playing(asset):EmberdeepGymPreview.SceneOpen);

        // The board being painted: the gym scene's (edit mode) or the playtest's arena (Play).
        Transform BoardRoot
        {
            get
            {
                if(!EditorApplication.isPlaying)return EmberdeepGymPreview.FindRoot();
                var game=EmberdeepGymPlay.Game;return game?game.Arena:null;
            }
        }
        EmberdeepHexBoard PaintBoard=>EditorApplication.isPlaying?EmberdeepSession.Run?.Board:preview?.Board;

        // ---- Scene GUI ----------------------------------------------------------------------------------------------
        void OnSceneGUI(SceneView view)
        {
            if(!asset)return;
            var root=BoardRoot;if(!root)return;
            var e=Event.current;
            int id=GUIUtility.GetControlID(controlHint,FocusType.Passive);
            bool active=PaintingActive;
            if(active)
            {
                if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(id);
                UpdateHover(root,e);
                HandleInput(view,e,id,root);
            }
            if(e.type==EventType.Repaint)
            {
                DrawOverlays(root,active);
            }
            if(active || tab==Tab.Test && fire!=null)DrawCornerPanel(view,active);
        }
        void UpdateHover(Transform root,Event e)
        {
            if(e.type!=EventType.MouseMove && e.type!=EventType.MouseDrag && e.type!=EventType.MouseDown && e.type!=EventType.ScrollWheel)return; // never Layout: a command's Layout carries no mouse
            var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var o=root.InverseTransformPoint(ray.origin);var d=root.InverseTransformPoint(ray.origin+ray.direction)-o;
            float s=0;var board=PaintBoard;
            bool hit=board!=null && board.Raycast(o,d,10000,out s);
            if(!hit){if(Mathf.Abs(d.y)<1e-6f){hovering=false;return;}s=-o.y/d.y;if(s<0){hovering=false;return;}}
            var p=o+d*s;var point=new Vector2(p.x,p.z);
            var spot=EmberdeepGymEdit.Spot(point.x,point.y,asset.Columns);
            if(!hovering || spot!=hover || (point-hoverPoint).sqrMagnitude>.0004f){hovering=true;hover=spot;hoverPoint=point;if(e.type==EventType.MouseMove)SceneView.RepaintAll();}
        }
        void HandleInput(SceneView view,Event e,int id,Transform root)
        {
            switch(e.type)
            {
                case EventType.MouseDown:
                    if(e.button!=0 || e.alt || !hovering)break;
                    BeginStroke(e.shift,e.control||e.command);GUIUtility.hotControl=id;e.Use();break;
                case EventType.MouseDrag:
                    if(GUIUtility.hotControl!=id || !stroking)break;
                    ContinueStroke();e.Use();break;
                case EventType.MouseUp:
                    if(GUIUtility.hotControl!=id)break;
                    EndStroke();GUIUtility.hotControl=0;e.Use();break;
                case EventType.ScrollWheel:
                    if(e.shift && !(e.control || e.command) && hovering && EmberdeepGymEdit.FindCabin(asset,hoverPoint,out var scrolled))
                    {
                        // Shift+scroll over a cabin, any tool: half a hex side per notch (Shift may turn the wheel sideways).
                        float notch=Mathf.Abs(e.delta.y)>=Mathf.Abs(e.delta.x)?e.delta.y:e.delta.x;
                        if(notch!=0 && EmberdeepGymEdit.SetCabinYaw(asset,scrolled,EmberdeepGymEdit.YawOf(asset,scrolled)+(notch<0?1:-1)*EmberdeepGymEdit.FineStep)){editVersion++;Edited();}
                        e.Use();break;
                    }
                    if(!(e.control || e.command) || !hovering)break;
                    if(EmberdeepGymEdit.Raise(asset,hover,e.delta.y<0?1:-1)){editVersion++;Edited();}
                    e.Use();break;
                case EventType.ValidateCommand:
                    if(e.commandName=="Copy" && selection.HasValue || e.commandName=="Paste" && clip!=null && hovering)e.Use();
                    break;
                case EventType.ExecuteCommand:
                    if(e.commandName=="Copy" && selection.HasValue){CopySelection();e.Use();}
                    else if(e.commandName=="Paste" && clip!=null && hovering){PasteAt(hover);e.Use();}
                    break;
                case EventType.KeyDown:
                    if(e.keyCode==KeyCode.Escape)
                    {
                        if(stroking){CancelStroke();e.Use();}
                        else if(selection.HasValue){selection=null;e.Use();}
                        else{painting=false;Repaint();e.Use();}
                    }
                    break;
            }
        }

        // ---- Strokes ------------------------------------------------------------------------------------------------
        void BeginStroke(bool shift,bool ctrl)
        {
            Undo.IncrementCurrentGroup();strokeGroup=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Gym "+(tool==GymTool.Paint?brush.ToString():tool.ToString()));
            stroking=true;strokeSpots.Clear();strokeStart=hover;strokeLower=shift;
            if(brush==GymBrush.CabinTurn && tool==GymTool.Paint)
            {
                // A click steps the cabin round at mouse-up; a drag aims its door (ContinueStroke).
                if(!EmberdeepGymEdit.FindCabin(asset,hoverPoint,out turnCabin)){Say("Turn cabin: click a cabin tile or a cabin spot.",true);stroking=false;return;}
                turning=true;turnDragged=false;turnBack=shift;turnFine=ctrl;turnDown=hoverPoint;return;
            }
            if(EmberdeepGymEdit.IsObjectBrush(brush) && tool!=GymTool.Height && tool!=GymTool.Select)
            {
                if(EmberdeepGymEdit.PlaceObject(asset,brush,hoverPoint,ctrl)){editVersion++;Edited();}
                stroking=false;return;
            }
            switch(tool)
            {
                case GymTool.Paint:PaintSpot(hover);break;
                case GymTool.Height:strokeSpots.Add(hover);if(EmberdeepGymEdit.Raise(asset,hover,shift?-1:1)){editVersion++;Edited();}break;
                case GymTool.Fill:
                {
                    int n=EmberdeepGymEdit.Fill(asset,hover,brush,out string why);
                    if(why!=null)Say(why,n==0);if(n>0){editVersion++;Edited(false);}
                    stroking=false;break;
                }
                case GymTool.Rectangle:case GymTool.Select:selectionA=selectionB=hover;break;
            }
        }
        void ContinueStroke()
        {
            if(turning)
            {
                // Aim: past a short drag the door follows the mouse, in FineStep steps (Ctrl held: free).
                if(!turnDragged && (hoverPoint-turnDown).sqrMagnitude<.15f*.15f)return;
                turnDragged=true;
                if((hoverPoint-turnCabin.At).sqrMagnitude<.2f*.2f)return; // too near its middle to read a direction
                float yaw=EmberdeepGymEdit.AimYaw(turnCabin.At,hoverPoint,Event.current.control||Event.current.command?0:EmberdeepGymEdit.FineStep);
                if(EmberdeepGymEdit.SetCabinYaw(asset,turnCabin,yaw)){editVersion++;Edited();}
                return;
            }
            switch(tool)
            {
                case GymTool.Paint:if(!EmberdeepGymEdit.IsObjectBrush(brush))PaintSpot(hover);break;
                case GymTool.Height:
                    if(strokeSpots.Add(hover) && EmberdeepGymEdit.Raise(asset,hover,strokeLower?-1:1)){editVersion++;Edited();}
                    break;
                case GymTool.Rectangle:case GymTool.Select:selectionB=hover;break;
            }
        }
        void PaintSpot(Vector2Int spot)
        {
            if(!strokeSpots.Add(spot))return;
            if(EmberdeepGymEdit.Paint(asset,spot,brush,out string why))
            {
                editVersion++;Edited();
                // Painted where a play tile gets in the way (red): said, not refused.
                if(EmberdeepGymEdit.LaysFieldTile(brush) && EmberdeepGymEdit.Danger(asset,spot,out string danger))Say($"({spot.x},{spot.y}) is red: {danger}.",true);
            }
            else if(why!=null)Say(why,true);
        }
        void EndStroke()
        {
            if(!stroking)return;
            stroking=false;
            if(turning)
            {
                turning=false;
                if(!turnDragged)
                {
                    float step=(turnFine?EmberdeepGymEdit.FineStep:EmberdeepGymEdit.TurnStep)*(turnBack?-1:1);
                    if(EmberdeepGymEdit.SetCabinYaw(asset,turnCabin,EmberdeepGymEdit.YawOf(asset,turnCabin)+step)){editVersion++;Edited();}
                }
                Say($"{(turnCabin.Spot?"Cabin spot "+(turnCabin.Index+1):"Cabin tile")} faces {EmberdeepGymEdit.YawOf(asset,turnCabin):0.#}°.");
            }
            else if(tool==GymTool.Rectangle && selectionA.HasValue)
            {
                if(EmberdeepGymEdit.IsTileBrush(brush))
                {
                    int n=EmberdeepGymEdit.Rectangle(asset,selectionA.Value,selectionB.Value,brush,out string why);
                    if(why!=null)Say(why,n==0);if(n>0){editVersion++;Edited(false);}
                }
                else Say("Rectangles lay tiles: pick a tile brush.",true);
                selectionA=selectionB=null;
            }
            else if(tool==GymTool.Select && selectionA.HasValue)
            {
                var a=selectionA.Value;var b=selectionB.Value;
                selection=new RectInt(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Abs(a.x-b.x)+1,Mathf.Abs(a.y-b.y)+1);
                selectionA=selectionB=null;
                Say($"Region {selection.Value.width} x {selection.Value.height}: Ctrl+C copies it, then Ctrl+V pastes at the mouse.");
            }
            Undo.CollapseUndoOperations(strokeGroup);
            RebuildSoon(true);
        }
        void CancelStroke()
        {
            stroking=false;turning=false;selectionA=selectionB=null;
            Undo.RevertAllDownToGroup(strokeGroup);asset.Invalidate();Edited(false);
        }
        void CopySelection()
        {
            if(!selection.HasValue)return;var r=selection.Value;
            clip=EmberdeepGymEdit.Copy(asset,new Vector2Int(r.xMin,r.yMin),new Vector2Int(r.xMax-1,r.yMax-1));
            Say($"Copied {clip.TileCount} tiles ({clip.Count} spots). Ctrl+V pastes with its lower-left corner at the mouse.");
        }
        void PasteAt(Vector2Int at)
        {
            if(clip==null)return;
            Undo.IncrementCurrentGroup();
            int n=EmberdeepGymEdit.Paste(asset,clip,at,out int skipped);
            if(skipped>0)Say($"Pasted; {skipped} field tiles fell outside the field's lattice and were left out.",true);
            if(n>0){editVersion++;Edited(false);}
        }
        internal void Focus(GymProblem p)
        {
            focusSpot=p.Spot;focusPoint=p.Point;focusUntil=EditorApplication.timeSinceStartup+4;
            var root=BoardRoot;var view=SceneView.lastActiveSceneView;
            Vector2? at=p.Point??(p.Spot.HasValue?EmberdeepGymEdit.Centre(asset,p.Spot.Value):(Vector2?)null);
            if(root && view && at.HasValue)view.LookAt(root.TransformPoint(new Vector3(at.Value.x,0,at.Value.y)),view.rotation,root.lossyScale.x*3.5f);
            SceneView.RepaintAll();
        }

        // ---- Tool choices (shortcuts and the palette) -----------------------------------------------------------------
        public void Pick(GymBrush b)
        {
            brush=b;
            if(EmberdeepGymEdit.IsObjectBrush(b) && tool!=GymTool.Paint)tool=GymTool.Paint;
            if(tool==GymTool.Height || tool==GymTool.Select)tool=GymTool.Paint;
            painting=true;Repaint();SceneView.RepaintAll();
        }
        public void Pick(GymTool t){tool=t;painting=true;Repaint();SceneView.RepaintAll();}
        static void Use(GymBrush b){if(Instance)Instance.Pick(b);}
        static void Use(GymTool t){if(Instance)Instance.Pick(t);}
        const string Sc="Emberdeep Level Gym/";
        [Shortcut(Sc+"Tree",typeof(GymShortcuts),KeyCode.Alpha1)] static void ScTree()=>Use(GymBrush.Tree);
        [Shortcut(Sc+"Tree on fire",typeof(GymShortcuts),KeyCode.Alpha2)] static void ScTreeFire()=>Use(GymBrush.TreeOnFire);
        [Shortcut(Sc+"Grass",typeof(GymShortcuts),KeyCode.Alpha3)] static void ScGrass()=>Use(GymBrush.Grass);
        [Shortcut(Sc+"Grass on fire",typeof(GymShortcuts),KeyCode.Alpha4)] static void ScGrassFire()=>Use(GymBrush.GrassOnFire);
        [Shortcut(Sc+"Clearing",typeof(GymShortcuts),KeyCode.Alpha5)] static void ScClearing()=>Use(GymBrush.Clearing);
        [Shortcut(Sc+"Cabin tile",typeof(GymShortcuts),KeyCode.Alpha6)] static void ScCabin()=>Use(GymBrush.Cabin);
        [Shortcut(Sc+"Rock (field)",typeof(GymShortcuts),KeyCode.Alpha7)] static void ScRock()=>Use(GymBrush.Rock);
        [Shortcut(Sc+"River (field)",typeof(GymShortcuts),KeyCode.Alpha8)] static void ScRiver()=>Use(GymBrush.River);
        [Shortcut(Sc+"Lawn (field)",typeof(GymShortcuts),KeyCode.Alpha9)] static void ScLawn()=>Use(GymBrush.Lawn);
        [Shortcut(Sc+"Border rock",typeof(GymShortcuts),KeyCode.Alpha7,ShortcutModifiers.Shift)] static void ScBRock()=>Use(GymBrush.BorderRock);
        [Shortcut(Sc+"Border river",typeof(GymShortcuts),KeyCode.Alpha8,ShortcutModifiers.Shift)] static void ScBRiver()=>Use(GymBrush.BorderRiver);
        [Shortcut(Sc+"Border lawn",typeof(GymShortcuts),KeyCode.Alpha9,ShortcutModifiers.Shift)] static void ScBLawn()=>Use(GymBrush.BorderLawn);
        [Shortcut(Sc+"Erase to border lawn",typeof(GymShortcuts),KeyCode.X)] static void ScErase()=>Use(GymBrush.EraseToLawn);
        [Shortcut(Sc+"Remove tile",typeof(GymShortcuts),KeyCode.X,ShortcutModifiers.Shift)] static void ScRemove()=>Use(GymBrush.Remove);
        [Shortcut(Sc+"Sheep home",typeof(GymShortcuts),KeyCode.S)] static void ScHome()=>Use(GymBrush.SheepHome);
        [Shortcut(Sc+"Cabin spot",typeof(GymShortcuts),KeyCode.C)] static void ScCabinSpot()=>Use(GymBrush.CabinSpot);
        [Shortcut(Sc+"Tower hint",typeof(GymShortcuts),KeyCode.T)] static void ScTower()=>Use(GymBrush.TowerHint);
        [Shortcut(Sc+"Turn cabin",typeof(GymShortcuts),KeyCode.E)] static void ScTurn()=>Use(GymBrush.CabinTurn);
        [Shortcut(Sc+"Paint",typeof(GymShortcuts),KeyCode.P)] static void ScPaint()=>Use(GymTool.Paint);
        [Shortcut(Sc+"Fill",typeof(GymShortcuts),KeyCode.G)] static void ScFill()=>Use(GymTool.Fill);
        [Shortcut(Sc+"Rectangle",typeof(GymShortcuts),KeyCode.R)] static void ScRect()=>Use(GymTool.Rectangle);
        [Shortcut(Sc+"Height",typeof(GymShortcuts),KeyCode.H)] static void ScHeight()=>Use(GymTool.Height);
        [Shortcut(Sc+"Select region",typeof(GymShortcuts),KeyCode.V)] static void ScSelect()=>Use(GymTool.Select);

        // ---- Drawing ------------------------------------------------------------------------------------------------
        static readonly Vector3[] hexBuffer=new Vector3[7];
        static Vector3[] Hex(Transform root,Vector2 centre,float y,float inset=1)
        {
            for(int k=0;k<6;k++)
            {
                var c=EmberdeepBoardLayout.CornerOffset((HexCorner)k)*inset;
                hexBuffer[k]=root.TransformPoint(new Vector3(centre.x+c.x,y,centre.y+c.y));
            }
            hexBuffer[6]=hexBuffer[0];return hexBuffer;
        }
        float TopAt(Vector2Int spot)
        {
            var board=PaintBoard;
            if(board!=null){int i=board.Find(spot.x,spot.y);if(i>=0)return EmberdeepHexTileView.TopOf(board.Tiles[i])+.01f;}
            return .02f;
        }
        Vector3 At(Transform root,Vector2 p,float lift=.05f)
        {
            var board=PaintBoard;float y=board!=null?board.LiftAt(p.x,p.y):0;
            return root.TransformPoint(new Vector3(p.x,y+lift,p.y));
        }
        public static Color BrushColor(GymBrush b)
        {
            if(EmberdeepGymEdit.TileOf(b,out var kind,out bool field,out bool burning))
            {
                var c=burning?new Color(1,.45f,.1f):EmberdeepHexTileView.PigmentOf(kind);
                if(kind==HexTileKind.River)c=new Color(.25f,.55f,.85f);
                if(!field)c=Color.Lerp(c,new Color(.55f,.55f,.55f),.35f);
                return c;
            }
            switch(b)
            {
                case GymBrush.EraseToLawn:return new Color(.6f,.75f,.45f);
                case GymBrush.Remove:return new Color(.85f,.2f,.2f);
                case GymBrush.SheepHome:return new Color(.95f,.95f,.9f);
                case GymBrush.CabinSpot:return new Color(.85f,.62f,.35f);
                case GymBrush.TowerHint:return new Color(.35f,.7f,1f);
                case GymBrush.CabinTurn:return new Color(1f,.8f,.45f);
                default:return new Color(.75f,.5f,.25f);
            }
        }
        void DrawOverlays(Transform root,bool active)
        {
            var zTest=Handles.zTest;Handles.zTest=UnityEngine.Rendering.CompareFunction.Always;
            float scale=root.lossyScale.x;
            if(showLattice && active)
            {
                Handles.color=new Color(1,.85f,.35f,.35f);
                for(int line=0;line<asset.FieldLines;line++)for(int c=line&1;c<asset.Columns;c+=2)
                {
                    var spot=new Vector2Int(c,line/2);
                    Handles.DrawAAPolyLine(1.5f,Hex(root,EmberdeepGymEdit.Centre(asset,spot),TopAt(spot),.97f));
                }
            }
            // With a brush that lays play tiles (trees, grass, fires...): every board tile safe (green outline; the gold
            // lattice inside is safe too) or in the way (red: EmberdeepGymEdit.Danger). Nothing is refused.
            if(active && EmberdeepGymEdit.LaysFieldTile(brush) && (tool==GymTool.Paint || tool==GymTool.Fill || tool==GymTool.Rectangle))
                foreach(var t in asset.Tiles)
                {
                    var spot=new Vector2Int(t.Column,t.Row);
                    bool danger=EmberdeepGymEdit.Danger(asset,spot,out _);
                    if(!danger && showLattice && EmberdeepGymEdit.InField(asset,spot))continue;
                    var hex=Hex(root,EmberdeepGymEdit.Centre(asset,spot),TopAt(spot),.9f);
                    if(danger){Handles.color=new Color(1,.2f,.15f,.25f);Handles.DrawAAConvexPolygon(hex);}
                    Handles.color=danger?new Color(1,.2f,.15f,.8f):new Color(.35f,1,.45f,.5f);Handles.DrawAAPolyLine(1.5f,hex);
                }
            if(showHeights && active)
            {
                foreach(var t in asset.Tiles)if(t.Height!=0)
                {
                    var spot=new Vector2Int(t.Column,t.Row);var c=EmberdeepGymEdit.Centre(asset,spot);
                    Handles.Label(root.TransformPoint(new Vector3(c.x,TopAt(spot)+.05f,c.y)),(t.Height>0?"+":"")+t.Height,t.Height>0?SceneStyles.Up:SceneStyles.Down);
                }
            }
            if(showObjects)DrawObjects(root,scale);
            if(fire!=null && showFireOnBoard && fire.Error==null)DrawFire(root);
            if(problems!=null && active)
            {
                Handles.color=new Color(1,.2f,.2f,.9f);
                foreach(var p in problems)
                {
                    if(p.Spot.HasValue)Handles.DrawAAPolyLine(4,Hex(root,EmberdeepGymEdit.Centre(asset,p.Spot.Value),TopAt(p.Spot.Value),.85f));
                    if(p.Point.HasValue)Handles.DrawWireDisc(At(root,p.Point.Value),root.up,.32f*scale);
                }
            }
            if(EditorApplication.timeSinceStartup<focusUntil)
            {
                Handles.color=Color.Lerp(Color.white,new Color(1,.3f,.2f),Mathf.PingPong((float)EditorApplication.timeSinceStartup*3,1));
                if(focusSpot.HasValue)Handles.DrawAAPolyLine(7,Hex(root,EmberdeepGymEdit.Centre(asset,focusSpot.Value),TopAt(focusSpot.Value),1.05f));
                if(focusPoint.HasValue)Handles.DrawWireDisc(At(root,focusPoint.Value),root.up,.45f*scale,4);
                SceneView.RepaintAll();
            }
            if(selection.HasValue)
            {
                var r=selection.Value;Handles.color=new Color(.4f,.9f,1,.9f);
                foreach(var s in EmberdeepGymEdit.RectSpots(new Vector2Int(r.xMin,r.yMin),new Vector2Int(r.xMax-1,r.yMax-1)))Handles.DrawAAPolyLine(2.5f,Hex(root,EmberdeepGymEdit.Centre(asset,s),TopAt(s),.9f));
            }
            if(active && hovering)DrawHover(root,scale);
            Handles.zTest=zTest;
        }
        void DrawHover(Transform root,float scale)
        {
            var color=BrushColor(brush);
            if(tool==GymTool.Height)color=strokeLower||Event.current.shift?new Color(.4f,.6f,1):new Color(1,.85f,.3f);
            if(tool==GymTool.Select)color=new Color(.4f,.9f,1);
            if(EmberdeepGymEdit.IsObjectBrush(brush) && tool==GymTool.Paint)
            {
                Handles.color=color;
                switch(brush)
                {
                    case GymBrush.SheepHome:
                    {
                        var p=Event.current.control?hoverPoint:EmberdeepGymEdit.SnapHome(asset,hoverPoint);
                        Handles.DrawWireDisc(At(root,p),root.up,.3f*scale,3);
                        // the lanes and sheep lines a home snaps to
                        Handles.color=new Color(1,1,1,.25f);
                        for(int line=0;line<EmberdeepGymEdit.SheepLines;line++)for(int g=0;g<=asset.Columns;g++)
                            Handles.DrawWireDisc(At(root,new Vector2(EmberdeepGymEdit.LaneX(g,asset.Columns),EmberdeepGymEdit.SheepLineZ(line,asset.FieldLines))),root.up,.08f*scale);
                        break;
                    }
                    case GymBrush.CabinSpot:Handles.DrawWireCube(At(root,hoverPoint,.3f),Vector3.one*.6f*scale);break;
                    case GymBrush.CabinTurn:
                    {
                        // The cabin under the mouse: a ring, its door arrow and its facing; while aiming, a line to the mouse.
                        var cabin=turning?turnCabin:default;
                        if(turning || EmberdeepGymEdit.FindCabin(asset,hoverPoint,out cabin))
                        {
                            float yaw=EmberdeepGymEdit.YawOf(asset,cabin);
                            Handles.DrawWireDisc(At(root,cabin.At,.04f),root.up,.62f*scale,3);
                            DrawDoor(root,cabin.At,yaw,scale,color,.95f);
                            if(turning && turnDragged){Handles.color=new Color(1,1,1,.5f);Handles.DrawDottedLine(At(root,cabin.At,.06f),At(root,hoverPoint,.06f),3);}
                            Handles.Label(At(root,cabin.At,.9f),$"{yaw:0.#}°",SceneStyles.Tag);
                        }
                        else{Handles.color=new Color(.7f,.7f,.7f,.6f);Handles.DrawWireDisc(At(root,hoverPoint,.04f),root.up,.25f*scale,1.5f);}
                        break;
                    }
                    default:
                    {
                        // A tower hint: the hovered tile, outlined, and its middle (where the tower stands).
                        var p=EmberdeepGymEdit.Centre(asset,hover);
                        Handles.DrawAAPolyLine(3,Hex(root,p,TopAt(hover),.9f));
                        Handles.DrawSolidDisc(At(root,p,.08f),root.up,.12f*scale);
                        break;
                    }
                }
                return;
            }
            Handles.color=color;
            if((tool==GymTool.Rectangle || tool==GymTool.Select) && selectionA.HasValue)
            {
                foreach(var s in EmberdeepGymEdit.RectSpots(selectionA.Value,selectionB.Value))Handles.DrawAAPolyLine(3,Hex(root,EmberdeepGymEdit.Centre(asset,s),TopAt(s),.92f));
                return;
            }
            if(tool==GymTool.Fill)
            {
                if(fillPreview==null || fillPreviewAt!=hover || fillPreviewVersion!=editVersion){fillPreview=EmberdeepGymEdit.FillSpots(asset,hover);fillPreviewAt=hover;fillPreviewVersion=editVersion;}
                var fill=color;fill.a=.35f;Handles.color=fill;
                foreach(var s in fillPreview)Handles.DrawAAConvexPolygon(Hex(root,EmberdeepGymEdit.Centre(asset,s),TopAt(s),.9f));
                Handles.color=color;
            }
            if(clip!=null && Event.current.control && tool!=GymTool.Fill)
            {
                Handles.color=new Color(.4f,.9f,1,.8f);
                foreach(var s in EmberdeepGymEdit.PasteSpots(clip,hover))Handles.DrawAAPolyLine(2,Hex(root,EmberdeepGymEdit.Centre(asset,s),TopAt(s),.9f));
                Handles.color=color;
            }
            var hex=Hex(root,EmberdeepGymEdit.Centre(asset,hover),TopAt(hover));
            var solid=color;solid.a=.4f;Handles.color=solid;Handles.DrawAAConvexPolygon(hex);
            Handles.color=color;Handles.DrawAAPolyLine(4,Hex(root,EmberdeepGymEdit.Centre(asset,hover),TopAt(hover)));
        }
        void DrawObjects(Transform root,float scale)
        {
            for(int i=0;i<asset.SheepHomes.Count;i++)
            {
                var p=At(root,asset.SheepHomes[i],.02f);Handles.color=new Color(1,1,1,.9f);
                Handles.DrawWireDisc(p,root.up,.26f*scale,2);Handles.Label(p+Vector3.up*.3f*scale,"S"+(i+1),SceneStyles.Tag);
            }
            for(int i=0;i<asset.CabinSpots.Count;i++)
            {
                var p=At(root,asset.CabinSpots[i],.02f);Handles.color=new Color(.95f,.7f,.4f,.9f);
                Handles.DrawWireCube(p+Vector3.up*.3f*scale,Vector3.one*.62f*scale);Handles.Label(p+Vector3.up*.8f*scale,"cabin "+(i+1),SceneStyles.Tag);
            }
            // Every cabin's door (tiles and spots): which way it faces.
            foreach(var cabin in EmberdeepGymEdit.Cabins(asset))DrawDoor(root,cabin.At,EmberdeepGymEdit.YawOf(asset,cabin),scale,new Color(1,.8f,.45f,.85f),.7f);
            // Tower hints: the tile outlined, a disc in its middle and a mast to a T label (rain radius as a faint ring).
            for(int i=0;i<asset.TowerHints.Count;i++)
            {
                var spot=new Vector2Int(asset.TowerHints[i].Column,asset.TowerHints[i].Row);var c=EmberdeepGymEdit.Centre(asset,spot);var p=At(root,c,.03f);
                Handles.color=new Color(.35f,.7f,1,.95f);Handles.DrawAAPolyLine(3,Hex(root,c,TopAt(spot),.86f));
                Handles.DrawSolidDisc(p,root.up,.14f*scale);
                Handles.DrawLine(p,p+Vector3.up*1.2f*scale,3);Handles.Label(p+Vector3.up*1.35f*scale,"T"+(i+1),SceneStyles.Tag);
                Handles.color=new Color(.35f,.7f,1,.35f);Handles.DrawWireDisc(p,root.up,EmberdeepPieceTuning.TowerRadius*scale,1.5f);
            }
        }
        // An arrow from a cabin's middle out of its door (yaw 0: toward the player, -z), length board units.
        void DrawDoor(Transform root,Vector2 at,float yaw,float scale,Color color,float length)
        {
            var dir=Quaternion.Euler(0,yaw,0)*Vector3.back;var side=Vector3.Cross(Vector3.up,dir);
            var tip=at+new Vector2(dir.x,dir.z)*length;var back=tip-new Vector2(dir.x,dir.z)*.22f;
            var a=back+new Vector2(side.x,side.z)*.13f;var b=back-new Vector2(side.x,side.z)*.13f;
            Handles.color=color;
            Handles.DrawAAPolyLine(4,At(root,at,.08f),At(root,tip,.08f));
            Handles.DrawAAConvexPolygon(At(root,tip,.08f),At(root,a,.08f),At(root,b,.08f));
        }
        void DrawFire(Transform root)
        {
            float t=fireTime;
            for(int i=0;i<fire.CatchAt.Length;i++)
            {
                if(!fire.Fuel[i])continue;
                var top=fire.Top[i];var centre=new Vector2(top.x,top.z);float y=top.y+.03f;
                int state=fire.StateAt(i,t);float at=fire.CatchAt[i];
                Color c;
                if(state==2)c=new Color(.12f,.1f,.09f,.75f);
                else if(state==1)c=new Color(1,.35f,.05f,.8f);
                else if(float.IsPositiveInfinity(at))c=new Color(.3f,.8f,.4f,.18f);
                else{float k=fire.End>0?Mathf.Clamp01(at/Mathf.Max(1,fire.LastCatch)):0;c=Color.Lerp(new Color(1,.95f,.35f,.35f),new Color(.75f,.1f,.1f,.35f),k);}
                Handles.color=c;Handles.DrawAAConvexPolygon(Hex(root,centre,y,.88f));
                if(!float.IsPositiveInfinity(at))Handles.Label(root.TransformPoint(new Vector3(centre.x,y+.1f,centre.y)),at<=0?"start":at.ToString("0"),state>0?SceneStyles.FireOn:SceneStyles.FireLater);
            }
        }

        // ---- Corner panel -------------------------------------------------------------------------------------------
        void DrawCornerPanel(SceneView view,bool active)
        {
            Handles.BeginGUI();
            SceneStyles.Init();
            float w=372,h=(active?148:0)+(fire!=null && fire.Error==null && (tab==Tab.Test || showFireOnBoard)?22:0);if(h<=0){Handles.EndGUI();return;}var rect=new Rect(8,view.position.height-h-34,w,h);
            GUI.Box(rect,GUIContent.none,SceneStyles.Panel);
            GUILayout.BeginArea(new Rect(rect.x+8,rect.y+6,w-16,h-10));
            if(active)
            {
                string toolName=tool==GymTool.Paint?(brush==GymBrush.CabinTurn?"TURN":EmberdeepGymEdit.IsObjectBrush(brush)?"PLACE":"PAINT"):tool.ToString().ToUpperInvariant();
                GUILayout.BeginHorizontal();
                var swatch=GUILayoutUtility.GetRect(18,18,GUILayout.Width(18),GUILayout.Height(18));
                EditorGUI.DrawRect(swatch,tool==GymTool.Height?new Color(1,.85f,.3f):tool==GymTool.Select?new Color(.4f,.9f,1):BrushColor(brush));
                GUILayout.Space(4);
                GUILayout.Label(tool==GymTool.Height?"HEIGHT  click +1, Shift+click -1":tool==GymTool.Select?"SELECT a region to copy":toolName+"  "+BrushName(brush),SceneStyles.Head);
                GUILayout.EndHorizontal();
                GUILayout.Label(HoverText(),SceneStyles.Line);
                GUILayout.Space(2);
                GUILayout.Label(Legend,SceneStyles.Legend);
            }
            if(fire!=null && fire.Error==null && (tab==Tab.Test || showFireOnBoard))
                GUILayout.Label($"FIRE PREVIEW  t = {fireTime:0.0} s   burning {fire.BurningAt(fireTime)}   burnt trees {fire.BurntTreesAt(fireTime)}/{fire.BurnLimit}",SceneStyles.Line);
            GUILayout.EndArea();
            Handles.EndGUI();
        }
        const string Legend="1 tree  2 tree on fire  3 grass  4 grass on fire  5 clearing  6 cabin\n7 rock  8 river  9 lawn  (Shift+7/8/9: border rock / river / lawn)\nX erase to border lawn   Shift+X remove the tile\nS sheep home   C cabin spot   T tower hint (no tree, cabin or water)\nE turn a cabin: click 60° (Ctrl 30°, Shift back), drag to aim its door\nP paint   G fill   R rectangle   H height   V select a region\nCtrl+scroll: height ±1   Shift+scroll: turn a cabin 30°   Ctrl+C / V   Ctrl+Z\nAlt+drag: orbit   Esc: stop painting";
        string HoverText()
        {
            if(!hovering)return "(the mouse is off the board)";
            var s=$"({hover.x},{hover.y})";
            if(EmberdeepGymEdit.TryTile(asset,hover,out var t))
            {
                s+=$"  {t.Kind}{(t.Burning?" on fire":"")}  {(t.Field?"field":"border")}  height {t.Height:+0;-0;0}";
                var board=PaintBoard;int i=board!=null?board.Find(hover.x,hover.y):-1;
                if(i>=0)s+=$"  lift {board.Tiles[i].Lift*FireMiniature.Scale*100:0.0} cm{(board.Tiles[i].Jut?"  jut":"")}{(board.Tiles[i].Apron?"  apron":"")}";
            }
            else s+="  empty (no tile)";
            if(EmberdeepGymEdit.FindCabin(asset,hoverPoint,out var cabin))s+=$"  · {(cabin.Spot?"cabin spot "+(cabin.Index+1):"cabin")} faces {EmberdeepGymEdit.YawOf(asset,cabin):0.#}°";
            if(EmberdeepGymEdit.Danger(asset,hover,out string danger))s+="  · RED: "+danger;
            else s+=EmberdeepGymEdit.InField(asset,hover)?"  · safe (in the field)":"  · safe (green; plays like the field)";
            if(fire!=null && fire.Error==null)
            {
                var board=PaintBoard;int i=board!=null?board.Find(hover.x,hover.y):-1;
                if(i>=0 && i<fire.CatchAt.Length && fire.Fuel[i])s+=float.IsPositiveInfinity(fire.CatchAt[i])?"  · never catches":$"  · catches at {fire.CatchAt[i]:0.0} s";
            }
            return s;
        }
        public static string BrushName(GymBrush b)=>b switch
        {
            GymBrush.TreeOnFire=>"Tree on fire",GymBrush.GrassOnFire=>"Grass on fire",GymBrush.Cabin=>"Cabin tile",
            GymBrush.Rock=>"Rock (field)",GymBrush.River=>"River (field)",GymBrush.Lawn=>"Lawn (field)",
            GymBrush.BorderLawn=>"Border lawn",GymBrush.BorderRock=>"Border rock",GymBrush.BorderRiver=>"Border river",
            GymBrush.EraseToLawn=>"Erase to border lawn",GymBrush.Remove=>"Remove tile",GymBrush.SheepHome=>"Sheep home",
            GymBrush.CabinSpot=>"Cabin spot",GymBrush.TowerHint=>"Tower hint",GymBrush.CabinTurn=>"Turn cabin",_=>b.ToString(),
        };

        static class SceneStyles
        {
            public static GUIStyle Panel,Head,Line,Legend,Tag,Up,Down,FireOn,FireLater;
            public static void Init()
            {
                if(Panel!=null)return;
                var bg=new Texture2D(1,1){hideFlags=HideFlags.HideAndDontSave};bg.SetPixel(0,0,new Color(.08f,.08f,.09f,.82f));bg.Apply();
                Panel=new GUIStyle{normal={background=bg}};
                Head=new GUIStyle(EditorStyles.boldLabel){fontSize=13,normal={textColor=Color.white}};
                Line=new GUIStyle(EditorStyles.label){wordWrap=true,normal={textColor=new Color(.92f,.92f,.88f)}};
                Legend=new GUIStyle(EditorStyles.miniLabel){wordWrap=true,normal={textColor=new Color(.75f,.78f,.74f)}};
                Tag=new GUIStyle(EditorStyles.whiteMiniLabel){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
                Up=new GUIStyle(EditorStyles.whiteMiniLabel){alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(1,.85f,.4f)}};
                Down=new GUIStyle(EditorStyles.whiteMiniLabel){alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(.55f,.75f,1)}};
                FireOn=new GUIStyle(EditorStyles.whiteMiniLabel){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
                FireLater=new GUIStyle(EditorStyles.whiteMiniLabel){alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(1,.95f,.75f)}};
            }
        }
    }
}
