using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FireRescue.Tests
{
    // Forest UI skin (owner item 10, 2026-12-03): the shared materials and their textures, the plaque slicing, and the
    // frame mesh (deterministic, two submeshes, ivy kept out of the board's middle, the orb only on big boards).
    public sealed class EmberdeepForestSkinTests
    {
        [Test] public void SkinMaterialsCarryTheOwnersTexturesImportedForQuest()
        {
            var sign=Resources.Load<Material>("EmberdeepForestSkin/Sign");var frame=Resources.Load<Material>("EmberdeepForestSkin/Frame");
            var cutout=Resources.Load<Material>("EmberdeepForestSkin/Cutout");
            Assert.NotNull(sign);Assert.NotNull(frame);Assert.NotNull(cutout);
            Assert.AreEqual("Emberdeep/Forest Sign",sign.shader.name);Assert.AreEqual("Emberdeep/Forest Frame",frame.shader.name);Assert.AreEqual("Emberdeep/Forest Cutout",cutout.shader.name);
            foreach(var (m,slot) in new[]{(sign,"_Canopy"),(sign,"_Bark"),(sign,"_Plaque"),(frame,"_Bark"),(frame,"_BarkMoss"),(cutout,"_MainTex")})
            {
                var texture=m.GetTexture(slot) as Texture2D;Assert.NotNull(texture,m.name+" "+slot);
                var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
                Assert.IsTrue(importer.mipmapEnabled,texture.name);Assert.LessOrEqual(importer.maxTextureSize,1024,texture.name);
                var android=importer.GetPlatformTextureSettings("Android");
                Assert.IsTrue(android.overridden && android.format.ToString().StartsWith("ASTC"),texture.name+" ASTC on Android");
                bool tiles=slot!="_Plaque" && slot!="_MainTex";
                Assert.AreEqual(tiles?TextureWrapMode.Repeat:TextureWrapMode.Clamp,importer.wrapMode,texture.name);
                if(slot=="_MainTex")Assert.IsTrue(importer.mipMapsPreserveCoverage,"ivy keeps its coverage down the mips");
            }
        }

        [Test] public void PlaqueSlicesFitAndKeepTheIvyClearOfShortLabels()
        {
            foreach(var (w,h) in new[]{(.68f,.085f),(.22f,.05f),(.35f,.05f),(.117f,.227f),(.05f,.05f),(.215f,.074f),(.30f,.044f),(.82f,.14f),(.086f,.061f)})
            {
                var slice=EmberdeepForestUi.PlaqueSlice(w,h,true);
                bool portrait=h>w*1.15f;float length=portrait?h:w,thick=portrait?w:h;
                Assert.Greater(slice.x,0);Assert.Greater(slice.y,0);Assert.LessOrEqual(slice.x+slice.y,length*.8f+1e-5f,$"{w}x{h}: caps fit");
                bool ivy=slice.w<1.5f;
                Assert.AreEqual(!portrait && length>=thick*EmberdeepForestUi.IvyPlaqueAspect,ivy,$"{w}x{h}: ivy only on long plaques");
                Assert.AreEqual(portrait?1:0,(int)slice.w%2,$"{w}x{h}: portrait flag");
                int repeats=(int)slice.z;Assert.GreaterOrEqual(repeats,1);
                Assert.AreEqual(ivy?1:0,repeats%2,$"{w}x{h}: odd mirrored repeats with the ivy cap, even passes without");
            }
            Assert.GreaterOrEqual(EmberdeepForestUi.PlaqueSlice(.35f,.05f,false).w,2,"slider tracks never get the ivy");
        }

        [Test] public void FrameMeshIsDeterministicAndKeepsTheBoardsMiddleClear()
        {
            foreach(var (sx,sy) in new[]{(.9f,.82f),(.615f,.347f),(.5f,.15f),(.142f,.183f),(.675f,.418f)})
            {
                var a=EmberdeepForestFrameMesh.Build(sx,sy,.025f,1234,out var orb,out bool hasOrb);
                var b=EmberdeepForestFrameMesh.Build(sx,sy,.025f,1234,out _,out _);
                var c=EmberdeepForestFrameMesh.Build(sx,sy,.025f,99,out _,out _);
                try
                {
                    Assert.AreEqual(2,a.subMeshCount);Assert.Greater(a.GetIndexCount(0),0);Assert.Greater(a.GetIndexCount(1),0);
                    CollectionAssert.AreEqual(a.vertices,b.vertices,"same seed, same board");
                    Assert.AreNotEqual(a.vertices.Length==c.vertices.Length && a.vertices.SequenceEqual(c.vertices),true,"another seed, other ivy");
                    Assert.AreEqual(sx>=EmberdeepForestFrameMesh.OrbBoardWidth,hasOrb,$"{sx}x{sy}: orb only on big boards");
                    if(hasOrb)Assert.AreEqual(sy*.5f,orb.y,.03f,"the orb sits on the top rail");
                    // No ivy card reaches into the middle of the board, where its labels and buttons are.
                    var vertices=a.vertices;var cards=a.GetIndices(1);
                    for(int i=0;i<cards.Length;i+=3)
                    {
                        var centre=(vertices[cards[i]]+vertices[cards[i+1]]+vertices[cards[i+2]])/3;
                        Assert.IsFalse(Mathf.Abs(centre.x)<sx*.5f*.7f && Mathf.Abs(centre.y)<sy*.5f*.55f,$"{sx}x{sy}: an ivy card over the middle at {centre}");
                    }
                    var size=a.bounds.size;
                    Assert.Less(size.x,sx+.12f);Assert.Less(size.y,sy+.16f);
                    Assert.Less(a.vertexCount,12000,"vertex budget per board");
                }
                finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(c);}
            }
        }
    }
}
