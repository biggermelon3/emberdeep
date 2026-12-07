using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // LoopSpec §8 (workstream LV): every hand-authored level laid out on the real fireground in its Plan look (time
    // stopped, whitish grade, forecast rings), seen from the seated desktop eye, plus a straight-down view. Writes
    // Logs/EmberdeepLevels/stage<N>-plan.png, stage<N>-above.png and levels.txt (what each board holds), then the same two
    // views 2 s after the bell (stage<N>-fight.png, stage<N>-fight-above.png) and a low view of the near edge (stage<N>-edge.png).
    // Env (set in the editor process, e.g. from execute_code): EMBERDEEP_LEVEL_CAPTURES = output folder instead of
    // Logs/EmberdeepLevels; EMBERDEEP_HEX_LEGACY_LOOK = 1 renders the 2026-12-02 hex plates (EmberdeepHexTileView.LegacyLook);
    // EMBERDEEP_HEX_BEFORE_AFTER = 1 does both, into <folder>/before and <folder>/after.
    // EMBERDEEP_HEIGHTS_BEFORE_AFTER = 1: before = flat tiles, no tile variety (EmberdeepHexBoard.Flat,
    // EmberdeepHexTileView.DecorOff), after = heights and variety (2026-12-05), into <folder>/before and <folder>/after.
    // EMBERDEEP_HEIGHT_SCALES = 2,2.5,3 (item 3, 2026-12-05 round 2): one pass per EmberdeepHexBoard.HeightScale, into
    // <folder>/x2, <folder>/x2.5, <folder>/x3. Each pass also stands a tower on the level's first hint tile (levels with
    // towers; tile centres since 2026-12-05, no footings: a tile has one height) and shoots it close: stage<N>-tower.png.
    public sealed class EmberdeepLevelCapturePlayTests
    {
        static string Root=>string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("EMBERDEEP_LEVEL_CAPTURES"))?"Logs/EmberdeepLevels":System.Environment.GetEnvironmentVariable("EMBERDEEP_LEVEL_CAPTURES");
        string Folder;
        bool legacyLook,flat,decorOff;
        float heightScale;
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        int[] hints;

        [UnityTest,Timeout(900000)] public IEnumerator EveryLevelInItsPlanLookFromTheSeat()
        {
            // Retire the first-time ghost hands so they stay out of the captures (restored in TearDown).
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            foreach(var m in Moves)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),99);
            legacyLook=EmberdeepHexTileView.LegacyLook;flat=EmberdeepHexBoard.Flat;decorOff=EmberdeepHexTileView.DecorOff;heightScale=EmberdeepHexBoard.HeightScale;
            bool heights=System.Environment.GetEnvironmentVariable("EMBERDEEP_HEIGHTS_BEFORE_AFTER")=="1";
            bool both=heights || System.Environment.GetEnvironmentVariable("EMBERDEEP_HEX_BEFORE_AFTER")=="1";
            var scales=(System.Environment.GetEnvironmentVariable("EMBERDEEP_HEIGHT_SCALES")??"").Split(new[]{','},System.StringSplitOptions.RemoveEmptyEntries)
                .Select(v=>float.Parse(v.Trim(),CultureInfo.InvariantCulture)).ToArray();
            var looks=both?new[]{true,false}:new[]{System.Environment.GetEnvironmentVariable("EMBERDEEP_HEX_LEGACY_LOOK")=="1"};
            int passes=scales.Length>0?scales.Length:looks.Length;
            for(int pass=0;pass<passes;pass++)
            {
            bool legacy=scales.Length>0?false:looks[pass];
            if(scales.Length>0)EmberdeepHexBoard.HeightScale=scales[pass];
            else if(heights){EmberdeepHexBoard.Flat=legacy;EmberdeepHexTileView.DecorOff=legacy;}else EmberdeepHexTileView.LegacyLook=legacy;
            Folder=scales.Length>0?Root+"/x"+scales[pass].ToString("0.##",CultureInfo.InvariantCulture):both?Root+(legacy?"/before":"/after"):Root;
            Directory.CreateDirectory(Folder);var log=new StringBuilder();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
                typeof(FireRun).GetProperty("Stage").SetValue(run,stage);Assert.IsTrue(run.StartStage(true));
                yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
                var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.AreSame(run,game.Run);
                game.SendMessage("OnApplicationFocus",true);
                yield return Wait(1.4f); // the Plan look warms the fire, then freezes it; the rim re-measures each second
                Assert.AreEqual(FirePhase.Preparing,run.Phase,"stage "+stage+": still in Plan");
                Assert.AreSame(EmberdeepLevels.For(stage),run.Level);
                var reach=EmberdeepBoardFitPlayTests.Measure(game);
                Capture(game,$"{Folder}/stage{stage}-plan.png",reach.MidAngle);
                CaptureFromAbove(game,$"{Folder}/stage{stage}-above.png");
                log.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "stage {0} ({1}): {2}x{3} field, {4} trees ({5} alight), {6} grass, {7} cabins, {8} sheep, pieces {9} tower {10} excavator{11}, "+
                    "wind {12:0} deg {13:0.0}, limit {14}, par {15:0} s, forecast cell {16} in {17:0.0} s; front row {18:F3} m, back row {19:F3} m; "+
                    "board {20} tiles, {21} rock, {22} river, {23} fords, {24} boulders, decor {25}/{26} clusters, rain fan {27}, tile mesh {28} verts, lifts {29:0.000}..{30:0.000} (height scale {31:0.##})",
                    stage,run.StageName,run.FieldColumns,run.FieldRows,run.Trees.Length,run.Burning,run.Grass.Length,run.CabinsTotal,run.Animals.Length,
                    run.PieceSet.Towers,0,"",run.WindPlan.Degrees,run.WindPlan.Strength,
                    run.BurnLimit,run.ParTime,run.ForecastCell(0),run.ForecastSeconds(0),reach.FrontRow,reach.BackRow,
                    run.Board.Tiles.Length,run.Board.Tiles.Count(t=>t.Kind==HexTileKind.Rock),run.Board.Tiles.Count(t=>t.Kind==HexTileKind.River),run.Board.Fords.Length,
                    game.HexTiles?game.HexTiles.Boulders:0,game.BoardFit?game.BoardFit.DecorPlaced:0,game.BoardFit?game.BoardFit.DecorGroups:0,run.FanUnlocked?"on":"off",game.HexTiles && game.HexTiles.Mesh?game.HexTiles.Mesh.vertexCount:0,
                    run.Board.MinLift,run.Board.MaxLift,EmberdeepHexBoard.HeightScale));
                if(scales.Length>0)yield return CaptureTower(game,$"{Folder}/stage{stage}-tower.png",log);
                // The same board in colour once the fire runs (hex tiles, 2026-12-02: the tile plates' moss, straw and soil).
                run.BeginCountdown();
                for(int i=0;i<400 && run.Phase==FirePhase.Preparing;i++)yield return null;
                yield return Wait(2f);
                Capture(game,$"{Folder}/stage{stage}-fight.png",reach.MidAngle);
                CaptureFromAbove(game,$"{Folder}/stage{stage}-fight-above.png");
                CaptureEdge(game,$"{Folder}/stage{stage}-edge.png");
                game.ReturnToMenu();yield return Wait(.3f);
            }
            File.WriteAllText(Folder+"/levels.txt",log.ToString());Debug.Log("[EmberdeepLevels]\n"+log);
            }
        }
        [TearDown] public void Restore()
        {
            EmberdeepHexTileView.LegacyLook=legacyLook;EmberdeepHexBoard.Flat=flat;EmberdeepHexTileView.DecorOff=decorOff;
            if(heightScale>0)EmberdeepHexBoard.HeightScale=heightScale;
            if(hints!=null)for(int i=0;i<Moves.Length;i++)if(hints[i]<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(Moves[i]));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(Moves[i]),hints[i]);
            PlayerPrefs.Save();hints=null;
        }

        // A tower on the level's first hint tile in Plan, close from the front left; the tower goes back to the tray after.
        static IEnumerator CaptureTower(FireRescueGame game,string path,StringBuilder log)
        {
            var run=game.Run;int tower=System.Array.FindIndex(run.Pieces,p=>p.Kind==FirePieceKind.Tower && !p.Placed);
            if(tower<0 || run.Level.TowerHints.Length==0)yield break;
            int best=run.SpotAt(run.Level.TowerHints[0]);
            if(best<0 || !run.PlacePiece(tower,best))yield break;
            yield return null;yield return null;
            var camera=game.Player.ViewCamera;var t=camera.transform;var position=t.position;var rotation=t.rotation;
            try
            {
                var at=run.Spots[best];var eye=game.Arena.TransformPoint(at+new Vector3(-1.5f,1.1f,-2.1f));var target=game.Arena.TransformPoint(at+Vector3.up*.35f);
                t.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,game.Arena.up));
                Capture(game,path,0,40,t.rotation);
            }
            finally{t.SetPositionAndRotation(position,rotation);}
            log.AppendLine(string.Format(CultureInfo.InvariantCulture,"  tower: hint {0}, spot {1}, lift {2:0.000}",run.Level.TowerHints[0],best,run.Spots[best].y));
            run.LiftPiece(tower);yield return null;
        }
        // Headset-like vertical field of view, head pitched to the middle of the board (as EmberdeepBoardFitPlayTests).
        static void Capture(FireRescueGame game,string path,float pitch,float fov=92,Quaternion? look=null)
        {
            var camera=game.Player.ViewCamera;
            var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(1200,1100,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1200,1100,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.rotation=look??Quaternion.LookRotation(game.Arena.forward,Vector3.up)*Quaternion.Euler(pitch,0,0);camera.fieldOfView=fov;
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1200,1100),0,0);texture.Apply();
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        static void CaptureFromAbove(FireRescueGame game,string path)
        {
            var camera=game.Player.ViewCamera;var t=camera.transform;var position=t.position;var rotation=t.rotation;
            try
            {
                t.SetPositionAndRotation(game.Arena.TransformPoint(new Vector3(0,22,5.6f)),Quaternion.LookRotation(-game.Arena.up,game.Arena.forward));
                Capture(game,path,90,40);
            }
            finally{t.SetPositionAndRotation(position,rotation);}
        }
        // A low three-quarter view of the board's near edge (hex columns, 2026-12-04): from in front of the left front corner,
        // a little over the board top, looking across the front row.
        static void CaptureEdge(FireRescueGame game,string path)
        {
            var camera=game.Player.ViewCamera;var t=camera.transform;var position=t.position;var rotation=t.rotation;
            try
            {
                var eye=game.Arena.TransformPoint(new Vector3(-6.8f,1.1f,-1.6f));var target=game.Arena.TransformPoint(new Vector3(-.5f,-.35f,3.2f));
                t.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,game.Arena.up));
                Capture(game,path,0,48,t.rotation);
            }
            finally{t.SetPositionAndRotation(position,rotation);}
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
    }
}
