using CloudGarden.ShadowPuzzle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShapeOfMemory.Tests
{
    // The third hint's ghost of the pile (MemoryHintGhost). How it plays (shown, aimed, reset, paused, found): MemoryGamePlayTests.
    public class MemoryHintGhostTests
    {
        // The words, the picture, then the ghost: the last hint.
        [Test] public void TheGhostIsTheThirdAndLastHint()
        {
            Assert.AreEqual(3,MemoryProgress.MaxHints);Assert.AreEqual(MemoryProgress.MaxHints,MemoryHintGhost.Stage);
        }
        // Gone as the pile sinks into it (where the light and the lock take over), whole well away from it, with no jump.
        [Test] public void ItFadesAsThePileNearsAnAnswer()
        {
            foreach(float near in new[]{6f,10f})
            {
                Assert.AreEqual(0,MemoryHintGhost.Fade(0,near));Assert.AreEqual(0,MemoryHintGhost.Fade(near,near));
                Assert.AreEqual(1,MemoryHintGhost.Fade(near*MemoryHintGhost.FadeOut,near),1e-5f);Assert.AreEqual(1,MemoryHintGhost.Fade(180,near));
                float last=0;
                for(float a=0;a<=60;a+=.5f){float f=MemoryHintGhost.Fade(a,near);Assert.GreaterOrEqual(f,last);Assert.Less(f-last,.1f,"no jump");last=f;}
            }
        }
        // Its material ships (Resources, so builds carry the shader) and is see-through hint gold, drawn after the opaque world.
        [Test] public void ItsMaterialShipsAndIsSeeThroughGold()
        {
            var m=Resources.Load<Material>(MemoryHintGhost.MaterialPath);Assert.NotNull(m,"Resources/"+MemoryHintGhost.MaterialPath);
            Assert.AreEqual("ShapeOfMemory/PileGhost",m.shader.name);Assert.IsTrue(m.shader.isSupported,"the shader compiles");
            Assert.GreaterOrEqual(m.renderQueue,(int)RenderQueue.Transparent);Assert.IsTrue(m.HasProperty("_BaseColor"));
            var c=m.GetColor("_BaseColor");Assert.AreEqual(MemoryPalette.Gold.r,c.r,.01f,"hint gold");Assert.AreEqual(MemoryPalette.Gold.g,c.g,.01f);Assert.AreEqual(MemoryPalette.Gold.b,c.b,.01f);
        }
        // Every chapter: the ghost's pose (the design pose) is where the lock lands, and the start is far enough off it that the
        // ghost shows whole there.
        [Test] public void EveryChapterStartsFarEnoughForAWholeGhost()
        {
            foreach(var level in MemoryChapters.Load().chapters)
            {
                var p=new Torch2Projection(level,false);
                Assert.AreEqual(0,Torch2Projection.AngleToAnswers(level,p.Solution),.05f,level.name+": the design pose is an answer");
                float angle=Quaternion.Angle(p.Start,p.Solution);
                Assert.AreEqual(1,MemoryHintGhost.Fade(angle,MemoryHintGhost.NearOf(level)),1e-4f,$"{level.name} starts {angle:0} degrees from its design pose");
            }
        }
    }
}
