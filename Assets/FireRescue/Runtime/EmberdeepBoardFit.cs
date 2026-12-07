using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Squeezes the authored terrain to the compact board (EmberdeepBoardLayout.Z) once, when the fireground builds.
    // Flat parts (slate, soil, moss, creek, foam, path) move per vertex, so the creek stays a creek and the plinth stays
    // closed; decorations (rocks, rim growth, lanterns) move rigidly per connected piece, so nothing gets squashed.
    // Mesh names are kept: EmberdeepRimHud.MeasurePlinth finds Slate/Soil/Moss by name and the rim UI follows.
    // Needs the source meshes readable (EDV2_Terrain.fbx: Read/Write on); otherwise the terrain is left authored.
    //
    // Hex board (item 4, 2026-12-03; D2 2026-12-04): the board is solid hex tile columns to its own ragged edge
    // (EmberdeepHexBoard, EmberdeepHexTileView), and the tile cluster is the island. So on the compact board:
    //   - the whole authored terrain is HIDDEN (renderers off): plinth (slate, soil, moss top), path, creek (surface and
    //     foam), loose border rocks. Its meshes are still squeezed and keep their bounds, so it stays the measuring
    //     reference: EmberdeepRimHud.MeasurePlinth (rim strip, token, tray, results anchors) and the sky window's
    //     footprint are unchanged;
    //   - only the rim growth and the lanterns show, split into clusters (a fern, a flower clump, a lantern with its glow),
    //     and every level each cluster moves onto a border lawn tile's centre, standing on its top, or is hidden
    //     (PlaceDecor): no free decor.
    // EmberdeepHexTileView.LegacyLook (dev, before/after captures) skips both.
    public sealed class EmberdeepBoardFit : MonoBehaviour
    {
        static readonly string[] RigidParts={"BorderRocks","RimGrowth","Lantern"};
        static readonly string[] HiddenParts={"Path","CreekSurface","CreekFoam","BorderRocks","Slate","Soil","Moss"};
        static readonly string[] DecorParts={"RimGrowth","Lantern"}; // Lantern covers LanternGlow
        // A cluster moves at most this far to reach a tile centre; farther clusters are hidden.
        public const float DecorShift=1.8f;
        readonly List<Mesh> owned=new();
        public int FittedMeshes=>owned.Count;
        public int SkippedMeshes {get;private set;}
        public int HiddenMeshes {get;private set;}
        public bool Dressed {get;private set;}

        public static EmberdeepBoardFit Apply(Transform terrain,Transform arena)
        {
            var fit=terrain.gameObject.AddComponent<EmberdeepBoardFit>();fit.Fit(arena);return fit;
        }
        void Fit(Transform arena)
        {
            Dressed=!EmberdeepHexTileView.LegacyLook;
            foreach(var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                var source=filter.sharedMesh;if(!source)continue;
                if(Dressed && Starts(filter.name,HiddenParts))
                {
                    var r=filter.GetComponent<Renderer>();if(r){r.enabled=false;HiddenMeshes++;}
                }
                if(!source.isReadable){SkippedMeshes++;continue;}
                var toArena=arena.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var mesh=Instantiate(source);mesh.name=source.name;
                if(Starts(filter.name,RigidParts))MovePieces(mesh,toArena);else Squeeze(mesh,toArena);
                mesh.RecalculateBounds();
                filter.sharedMesh=mesh;owned.Add(mesh);
                if(Dressed && Starts(filter.name,DecorParts))decor.Add(new DecorMesh{Mesh=mesh,Base=mesh.vertices,ToArena=toArena});
            }
            if(SkippedMeshes>0)Debug.LogWarning($"EMBERDEEP_BOARD_FIT {SkippedMeshes} terrain meshes are not readable (enable Read/Write on EDV2_Terrain.fbx); they keep the authored layout.");
            if(decor.Count>0)GroupDecor();
        }
        static bool Starts(string name,string[] parts){foreach(var part in parts)if(name.StartsWith(part,System.StringComparison.Ordinal))return true;return false;}

        static void Squeeze(Mesh mesh,Matrix4x4 toArena)
        {
            var fromArena=toArena.inverse;
            var vertices=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;
            bool hasNormals=normals.Length==vertices.Length,hasTangents=tangents.Length==vertices.Length;
            for(int i=0;i<vertices.Length;i++)
            {
                var p=toArena.MultiplyPoint3x4(vertices[i]);float k=EmberdeepBoardLayout.Slope(p.z);
                p.z=EmberdeepBoardLayout.Z(p.z);vertices[i]=fromArena.MultiplyPoint3x4(p);
                // A local z scale of k: normals by the inverse transpose, tangents by the map itself.
                if(hasNormals)
                {
                    var n=toArena.MultiplyVector(normals[i]);n.z/=k;normals[i]=fromArena.MultiplyVector(n).normalized;
                }
                if(hasTangents)
                {
                    var t=tangents[i];var d=toArena.MultiplyVector(new Vector3(t.x,t.y,t.z));d.z*=k;d=fromArena.MultiplyVector(d).normalized;
                    tangents[i]=new Vector4(d.x,d.y,d.z,t.w);
                }
            }
            mesh.vertices=vertices;if(hasNormals)mesh.normals=normals;if(hasTangents)mesh.tangents=tangents;
        }
        // Pieces are triangles joined by shared vertices or by vertices at the same position (flat-shaded rocks split
        // every face): the root vertex of each vertex's piece.
        static int[] PieceRoots(Mesh mesh,Vector3[] vertices)
        {
            int n=vertices.Length;var parent=new int[n];for(int i=0;i<n;i++)parent[i]=i;
            int Find(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
            void Union(int a,int b){a=Find(a);b=Find(b);if(a!=b)parent[a]=b;}
            var welded=new Dictionary<Vector3Int,int>();
            for(int i=0;i<n;i++)
            {
                var v=vertices[i];var key=new Vector3Int(Mathf.RoundToInt(v.x*1e4f),Mathf.RoundToInt(v.y*1e4f),Mathf.RoundToInt(v.z*1e4f));
                if(welded.TryGetValue(key,out int first))Union(i,first);else welded[key]=i;
            }
            var triangles=new List<int>();
            for(int s=0;s<mesh.subMeshCount;s++)
            {
                mesh.GetTriangles(triangles,s);
                for(int t=0;t+2<triangles.Count;t+=3){Union(triangles[t],triangles[t+1]);Union(triangles[t+1],triangles[t+2]);}
            }
            var roots=new int[n];for(int i=0;i<n;i++)roots[i]=Find(i);return roots;
        }
        // Each piece moves by the remap of its centre.
        static void MovePieces(Mesh mesh,Matrix4x4 toArena)
        {
            var vertices=mesh.vertices;int n=vertices.Length;var roots=PieceRoots(mesh,vertices);
            var sum=new Dictionary<int,Vector2>(); // x: z total, y: count
            var arena=new Vector3[n];
            for(int i=0;i<n;i++)
            {
                arena[i]=toArena.MultiplyPoint3x4(vertices[i]);int root=roots[i];
                sum.TryGetValue(root,out var acc);sum[root]=new Vector2(acc.x+arena[i].z,acc.y+1);
            }
            var fromArena=toArena.inverse;
            for(int i=0;i<n;i++)
            {
                var acc=sum[roots[i]];float centre=acc.x/acc.y;
                var p=arena[i];p.z+=EmberdeepBoardLayout.Z(centre)-centre;vertices[i]=fromArena.MultiplyPoint3x4(p);
            }
            mesh.vertices=vertices;
        }

        // ---- Decor on tile centres (hex board) ------------------------------------------------------------------------
        sealed class DecorMesh {public Mesh Mesh;public Vector3[] Base;public int[] Group;public Matrix4x4 ToArena;}
        readonly List<DecorMesh> decor=new();
        Vector2[] groupCentre=System.Array.Empty<Vector2>();
        bool[] groupTall=System.Array.Empty<bool>();
        // Tall clusters (the lanterns) only ever move outward or toward the player: from the tilted seat a lantern moved in or
        // back could stand in front of a between-level panel (EmberdeepUpgradeScreensPlayTests).
        public const float TallDecor=.5f;
        public int DecorGroups=>groupCentre.Length;
        public int DecorPlaced {get;private set;}
        // Arena x, z of each placed cluster's centre (tests: every one on a tile centre).
        public readonly List<Vector2> PlacedAt=new();
        // Pieces whose footprints (arena xz, grown by Touch) overlap form one cluster, across the decor meshes, so a lantern
        // keeps its glow and a plant its leaves.
        const float Touch=.03f;
        void GroupDecor()
        {
            var bounds=new List<Rect>();var pieceOf=new List<int[]>();var high=new List<float>();
            foreach(var d in decor)
            {
                var roots=PieceRoots(d.Mesh,d.Base);var local=new Dictionary<int,int>();var ids=new int[roots.Length];
                for(int i=0;i<roots.Length;i++)
                {
                    var p=d.ToArena.MultiplyPoint3x4(d.Base[i]);
                    if(!local.TryGetValue(roots[i],out int id)){id=bounds.Count;local[roots[i]]=id;bounds.Add(new Rect(p.x,p.z,0,0));high.Add(p.y);}
                    high[id]=Mathf.Max(high[id],p.y);
                    var r=bounds[id];r.xMin=Mathf.Min(r.xMin,p.x);r.xMax=Mathf.Max(r.xMax,p.x);r.yMin=Mathf.Min(r.yMin,p.z);r.yMax=Mathf.Max(r.yMax,p.z);bounds[id]=r;
                    ids[i]=id;
                }
                pieceOf.Add(ids);
            }
            int count=bounds.Count;var parent=new int[count];for(int i=0;i<count;i++)parent[i]=i;
            int Find(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
            for(int a=0;a<count;a++)for(int b=a+1;b<count;b++)
            {
                Rect ra=bounds[a],rb=bounds[b];
                if(ra.xMin-Touch<=rb.xMax && rb.xMin-Touch<=ra.xMax && ra.yMin-Touch<=rb.yMax && rb.yMin-Touch<=ra.yMax)
                {int x=Find(a),y=Find(b);if(x!=y)parent[x]=y;}
            }
            var group=new Dictionary<int,int>();var extent=new List<Rect>();var pieceGroup=new int[count];var tall=new List<bool>();
            for(int i=0;i<count;i++)
            {
                int root=Find(i);
                if(!group.TryGetValue(root,out int g)){g=extent.Count;group[root]=g;extent.Add(bounds[i]);tall.Add(false);}
                tall[g]|=high[i]>TallDecor;
                var e=extent[g];var r=bounds[i];e.xMin=Mathf.Min(e.xMin,r.xMin);e.xMax=Mathf.Max(e.xMax,r.xMax);e.yMin=Mathf.Min(e.yMin,r.yMin);e.yMax=Mathf.Max(e.yMax,r.yMax);extent[g]=e;
                pieceGroup[i]=g;
            }
            groupCentre=new Vector2[extent.Count];for(int g=0;g<extent.Count;g++)groupCentre[g]=extent[g].center;
            groupTall=tall.ToArray();
            for(int m=0;m<decor.Count;m++)
            {
                var ids=pieceOf[m];var groups=new int[ids.Length];for(int i=0;i<ids.Length;i++)groups[i]=pieceGroup[ids[i]];decor[m].Group=groups;
            }
        }
        // Every level (FireRescueGame.Trees.cs): each cluster goes to the nearest free slot (a border lawn tile's centre,
        // arena x, z) within DecorShift, nearest pairs first, standing on the tile's top (lift, arena y); the rest are
        // hidden. taken: slots already used (rim grove).
        public void PlaceDecor(IReadOnlyList<Vector2> slots,bool[] taken,IReadOnlyList<float> lifts)
        {
            DecorPlaced=0;PlacedAt.Clear();
            if(decor.Count==0)return;
            int groups=groupCentre.Length;var slotOf=new int[groups];for(int g=0;g<groups;g++)slotOf[g]=-1;
            var pairs=new List<(float d,int g,int s)>();
            for(int g=0;g<groups;g++)for(int s=0;s<slots.Count;s++)
            {
                float d=Vector2.Distance(groupCentre[g],slots[s]);if(d>DecorShift)continue;
                if(groupTall[g] && (Mathf.Abs(slots[s].x)<Mathf.Abs(groupCentre[g].x)-.05f || slots[s].y>groupCentre[g].y+.05f))continue;
                pairs.Add((d,g,s));
            }
            pairs.Sort((a,b)=>a.d.CompareTo(b.d));
            var used=new bool[slots.Count];if(taken!=null)for(int s=0;s<used.Length && s<taken.Length;s++)used[s]=taken[s];
            foreach(var p in pairs)if(slotOf[p.g]<0 && !used[p.s]){slotOf[p.g]=p.s;used[p.s]=true;DecorPlaced++;PlacedAt.Add(slots[p.s]);}
            foreach(var d in decor)
            {
                var fromArena=d.ToArena.inverse;var vertices=new Vector3[d.Base.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    int g=d.Group[i];var p=d.ToArena.MultiplyPoint3x4(d.Base[i]);
                    if(slotOf[g]>=0){var shift=slots[slotOf[g]]-groupCentre[g];p+=new Vector3(shift.x,lifts[slotOf[g]],shift.y);}
                    else p=new Vector3(groupCentre[g].x,-2,groupCentre[g].y); // hidden: collapsed under the plinth
                    vertices[i]=fromArena.MultiplyPoint3x4(p);
                }
                d.Mesh.vertices=vertices;d.Mesh.RecalculateBounds();
            }
        }
        void OnDestroy(){foreach(var mesh in owned)if(mesh)Destroy(mesh);owned.Clear();}
    }
}
