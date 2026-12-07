using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Item 4 (2026-12-03) / D2 (2026-12-04) on the real fireground, every level: the whole board is one tile mesh in one
    // draw within the vertex budget, the authored terrain is hidden (only the rim decor shows) and still measures the same,
    // and every decoration stands on a border lawn tile's centre, on its top.
    public sealed class EmberdeepHexBoardPlayTests
    {
        // Heights and tile variety (2026-12-05): the columns' step walls and the props raise the 12-04 budget (~6k).
        public const int MeshVertexBudget=30000,DecorTriangleBudget=20000; // 2026-12-05: 16.5-26.7k vertices per level
        [UnityTest] public IEnumerator EveryLevelIsOneTileMeshAndNoFreeDecor()
        {
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;string at="stage "+stage;
                typeof(FireRun).GetProperty("Stage").SetValue(run,stage);Assert.IsTrue(run.StartStage(true));
                yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
                var game=Object.FindFirstObjectByType<FireRescueGame>();game.SendMessage("OnApplicationFocus",true);
                yield return null;yield return null;
                var tiles=game.HexTiles;Assert.NotNull(tiles,at);
                Assert.AreEqual(run.Board.Tiles.Length,tiles.BoardTiles,at+": every board tile drawn");
                Assert.AreEqual(run.Tiles.Length,tiles.Tiles,at+": field tiles carry state");
                var renderer=tiles.GetComponent<MeshRenderer>();
                Assert.True(renderer.enabled,at);Assert.AreEqual(1,renderer.sharedMaterials.Length,at+": one draw");
                Assert.AreEqual("Emberdeep/Hex Tiles",renderer.sharedMaterial.shader.name,at);Assert.True(renderer.sharedMaterial.shader.isSupported,at);
                Assert.AreEqual(run.Board.Tiles.Count(t=>t.Kind==HexTileKind.Rock)*3,tiles.Boulders,at+": three stones per rock tile");
                if(run.Board.Fords.Length>0)Assert.Greater(tiles.FordStones,0,at);
                var mesh=tiles.GetComponent<MeshFilter>().sharedMesh;var bounds=mesh.bounds;
                // Heights (2026-12-05): over the highest tile, boulders and reeds are the tallest things.
                Assert.LessOrEqual(bounds.max.y,run.Board.MaxLift+.5f,at+": nothing tall in the tile mesh");
                // D2: solid columns hanging under the board, walls only where a side shows (12-03: ~9k vertices).
                Assert.LessOrEqual(bounds.min.y,-EmberdeepHexTileView.EdgeDepthMin+.01f,at+": edge columns hang down");
                Assert.GreaterOrEqual(bounds.min.y,-EmberdeepHexTileView.EdgeDepthMax-.01f,at);
                Assert.Greater(tiles.Walls,0,at);Assert.LessOrEqual(mesh.vertexCount,MeshVertexBudget,at+": vertex budget (columns, steps and the props)");
                // Tile variety (2026-12-05): props on the board, within the triangle budget.
                Debug.Log($"EMBERDEEP_TILE_MESH {at}: {mesh.vertexCount} verts, {mesh.triangles.Length/3} tris, {tiles.Props} props, {tiles.DecorTriangles} prop tris, lifts {run.Board.MinLift:0.00}..{run.Board.MaxLift:0.00}");
                Assert.Greater(tiles.Props,run.Board.Tiles.Length/2,at+": props on most tiles");
                Assert.LessOrEqual(tiles.DecorTriangles,DecorTriangleBudget,at+": prop triangle budget");

                // The terrain: everything but the rim decor hidden, the plinth measured as before.
                var fit=game.BoardFit;Assert.NotNull(fit,at);Assert.True(fit.Dressed,at);Assert.AreEqual(7,fit.HiddenMeshes,at);
                foreach(var r in fit.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(r.transform.parent!=fit.transform)continue;
                    bool decor=r.name.StartsWith("RimGrowth") || r.name.StartsWith("Lantern");
                    Assert.AreEqual(decor,r.enabled,at+": "+r.name+(decor?" shows":" hidden"));
                    if(r.name.StartsWith("Moss"))Assert.AreEqual(0,r.GetComponent<MeshFilter>().sharedMesh.bounds.max.y,.02f,at+": the moss keeps its measured top");
                }
                Assert.AreEqual(0,game.RimHud.Board.max.y,.05f,at);
                Assert.AreEqual(EmberdeepBoardLayout.CompactFront,game.RimHud.Board.min.z,.05f,at);Assert.AreEqual(EmberdeepBoardLayout.CompactBack,game.RimHud.Board.max.z,.05f,at);

                // No free decor: every placed cluster and every visible rim-grove tree is on a decor tile's centre.
                var slots=run.Board.DecorSlots.Select(i=>new Vector2(run.Board.Tiles[i].Position.x,run.Board.Tiles[i].Position.z)).ToArray();
                Assert.Greater(fit.DecorPlaced,0,at);
                foreach(var p in fit.PlacedAt)Assert.True(slots.Any(s=>(s-p).sqrMagnitude<1e-6f),at+": decor off a tile centre at "+p);
                Assert.AreEqual(fit.PlacedAt.Count,fit.PlacedAt.Distinct().Count(),at+": one decoration per tile");
                var grove=game.Arena.Find("Decorative healthy rim grove");Assert.NotNull(grove,at);
                foreach(Transform tree in grove)
                {
                    if(!tree.gameObject.activeSelf)continue;var p=new Vector2(tree.localPosition.x,tree.localPosition.z);
                    Assert.True(slots.Any(s=>(s-p).sqrMagnitude<1e-6f),at+": "+tree.name+" off a tile centre");
                    Assert.False(fit.PlacedAt.Any(s=>(s-p).sqrMagnitude<1e-6f),at+": "+tree.name+" shares its tile");
                    var authored=EmberdeepBoardLayout.RimGrove.Select(g=>g.At.y).Distinct().ToArray();
                    float top=EmberdeepHexTileView.TopOf(run.Board.Tiles[run.Board.TileAt(p.x,p.y)]); // its own tile's lift (2026-12-05)
                    Assert.True(authored.Any(y=>Mathf.Abs(tree.localPosition.y-(y+top))<1e-4f),at+": "+tree.name+" stands on its tile's top");
                }
                game.ReturnToMenu();yield return Wait(.3f);
            }
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
    }
}
