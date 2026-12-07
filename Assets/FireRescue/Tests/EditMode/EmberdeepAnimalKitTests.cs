using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Move=FireRescue.EmberdeepAnimalMotion.Move;

namespace FireRescue.Tests
{
    // Owner 2026-12-05: the Quirky Series animals replace the sheep. HOW TO PLAY keeps sheep, the levels mix all six, a pet
    // plays a random reaction, each animal has open sound slots (placeholder calls meanwhile), the credits give each
    // name its animal.
    public sealed class EmberdeepAnimalKitTests
    {
        static readonly EmberdeepAnimal[] All=(EmberdeepAnimal[])System.Enum.GetValues(typeof(EmberdeepAnimal));

        [Test] public void KitHasEveryAnimalWithItsModelPaletteClipsAndEyes()
        {
            var kit=EmberdeepAnimalKit.Load();Assert.NotNull(kit,"Resources/"+EmberdeepAnimalKit.ResourcePath);
            foreach(var animal in All)
            {
                var kind=kit.Kinds.FirstOrDefault(k=>k.Animal==animal);Assert.NotNull(kind,animal.ToString());
                Assert.NotNull(kind.Model,animal+" model");Assert.NotNull(kind.Material,animal+" material");
                Assert.AreEqual("Emberdeep/V2 Critter",kind.Material.shader.name,animal+" lit like the board");
                Assert.NotNull(kind.Material.GetTexture("_BaseMap"),animal+" palette");
                Assert.NotNull(kind.Voice,animal+" has its recorded call (Docs/Emberdeep/AnimalSounds.md)");
                foreach(var clip in EmberdeepAnimalMotion.ClipNames)Assert.NotNull(kind.Clip(clip),animal+" "+clip);
                var skin=kind.Model.GetComponentInChildren<SkinnedMeshRenderer>(true);Assert.NotNull(skin,animal+" skinned");
                foreach(var shape in new[]{"eyes.blink","eyes.happy","eyes.shrink","eyes.dead"})
                    Assert.GreaterOrEqual(skin.sharedMesh.GetBlendShapeIndex(shape),0,animal+" "+shape);
                Assert.Less(skin.sharedMesh.triangles.Length/3,3000,animal+" stays light for Quest");
            }
        }

        [Test] public void EveryLevelDealsAllSixInItsOwnStableOrder()
        {
            var orders=new HashSet<string>();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var run=EmberdeepLevelBot.Load(stage);var kinds=run.Animals.Select(a=>a.Kind).ToArray();
                Assert.AreEqual(kinds.Take(EmberdeepAnimalMix.Count).Count(),kinds.Take(EmberdeepAnimalMix.Count).Distinct().Count(),run.AnimalSeed+": no repeats in the first six");
                Assert.AreEqual(kinds,EmberdeepLevelBot.Load(stage).Animals.Select(a=>a.Kind).ToArray(),run.AnimalSeed+": the same animals every time");
                if(kinds.Length>1)Assert.IsFalse(kinds.All(k=>k==EmberdeepAnimal.Sheep),run.AnimalSeed+" is not all sheep");
                orders.Add(string.Join(",",kinds.Take(3)));
            }
            Assert.Greater(orders.Count,EmberdeepLevels.Count/2,"levels differ from each other");
            for(int i=1;i<30;i++)Assert.AreNotEqual(EmberdeepAnimalMix.At("x",i-1),EmberdeepAnimalMix.At("x",i),"never the same animal twice in a row, past six too");
        }

        // 2026-12-06: a level's mix seeds from its id, so renaming a level (CLOVER MEADOW, FERN SLOPE) never reshuffles it.
        [Test] public void ALevelsAnimalsFollowItsIdNotItsName()
        {
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var run=EmberdeepLevelBot.Load(stage);Assert.AreEqual(run.Level.Id,run.AnimalSeed);
                var renamed=EmberdeepLevels.Order.Levels[stage].ToLevel();renamed.Name="SOME OTHER NAME";renamed.NameZh="别名";
                var again=EmberdeepLevelBot.Load(stage,renamed);
                CollectionAssert.AreEqual(run.Animals.Select(a=>a.Kind).ToArray(),again.Animals.Select(a=>a.Kind).ToArray(),run.Level.Id);
            }
            // A level built in code with no id deals from its name, as before.
            var nameless=EmberdeepLevels.Order.Levels[1].ToLevel();nameless.Id="";
            Assert.AreEqual(nameless.Name,EmberdeepLevelBot.Load(1,nameless).AnimalSeed);
        }

        [Test] public void TheCampKeepsSheepAndTheFinaleFlockIsMixed()
        {
            var camp=FireRun.CampScene(new Vector3[0],new[]{Vector3.zero,Vector3.right});
            Assert.True(camp.Animals.All(a=>a.Kind==EmberdeepAnimal.Sheep),"HOW TO PLAY keeps the sheep");
            var spots=new Vector3[8];var kinds=new EmberdeepAnimal[8];
            for(int i=0;i<8;i++)kinds[i]=EmberdeepAnimalMix.At(EmberdeepCampPlay.FinaleSeed,i);
            var finale=FireRun.CampScene(new Vector3[0],spots,kinds);
            Assert.AreEqual(6,finale.Animals.Select(a=>a.Kind).Distinct().Count(),"the saved flock shows all six");
        }

        [Test] public void PetReactionsAreVariedAndNeverRepeatOnAnAnimal()
        {
            var seen=new HashSet<Move>();
            for(int animal=0;animal<8;animal++)
            {
                Move? last=null;
                for(int pet=0;pet<40;pet++)
                {
                    var m=EmberdeepAnimalMotion.Reaction(animal,pet,last);
                    Assert.Contains(m,EmberdeepAnimalMotion.Reactions);if(last.HasValue)Assert.AreNotEqual(last.Value,m);
                    seen.Add(m);last=m;
                }
            }
            Assert.AreEqual(EmberdeepAnimalMotion.Reactions.Length,seen.Count,"jump, spin, bounce, roll and clicked all show up");
            foreach(var m in EmberdeepAnimalMotion.Reactions)Assert.That(EmberdeepAnimalMotion.ReactionSeconds(m),Is.InRange(.5f,1.4f),m+" reads as a reaction");
        }

        [Test] public void CreditsGiveEachNameItsAnimal()
        {
            Assert.AreEqual(EmberdeepAnimal.Hog,EmberdeepCamp.CastAnimal("Yiyang Li"));
            Assert.AreEqual(EmberdeepAnimal.Jackrabbit,EmberdeepCamp.CastAnimal("Dan Qiao"));
            Assert.AreEqual(EmberdeepAnimal.Bear,EmberdeepCamp.CastAnimal("Anran Gong"));
            Assert.AreEqual(EmberdeepAnimal.Sheep,EmberdeepCamp.CastAnimal("Lei Qian"));
            Assert.AreEqual(EmberdeepAnimal.Deer,EmberdeepCamp.CastAnimal("Chenghao Li"));
            Assert.AreEqual(EmberdeepAnimal.Raccoon,EmberdeepCamp.CastAnimal("Ruizhe Shen"));
            var cast=new[]{"Anran Gong","Chenghao Li","Yiyang Li","Lei Qian","Dan Qiao","Ruizhe Shen"}; // the credits asset's names
            Assert.AreEqual(cast.Length,cast.Select(EmberdeepCamp.CastAnimal).Distinct().Count(),"one animal each");
            Assert.AreEqual(EmberdeepAnimal.Sheep,EmberdeepCamp.CastAnimal("Someone New"),"anyone else dances as a sheep");
            StringAssert.DoesNotContain("CC BY",EmberdeepCamp.SoundCredit,"every call is CC0 or public domain (raccoon swapped 2026-12-06)");StringAssert.Contains("Freesound",EmberdeepCamp.SoundCredit);
        }

        [Test] public void EveryAnimalHasAVoiceSetAndEmptySlotsGetAPlaceholder()
        {
            var go=new GameObject("Animal voices");
            try
            {
                var audio=go.AddComponent<EmberdeepSheepAudio>();var kit=EmberdeepAnimalKit.Load();
                foreach(var animal in All)
                {
                    var v=audio.VoicesOf(animal);
                    Assert.NotNull(v.Call,animal+" call");Assert.NotNull(v.Short,animal+" short");Assert.NotNull(v.Alarm,animal+" alarm");
                    Assert.NotNull(v.Cheer,animal+" cheer");Assert.NotNull(v.Pet,animal+" pet");
                    var kind=kit.Kinds.First(k=>k.Animal==animal);
                    Assert.AreEqual(animal!=EmberdeepAnimal.Sheep && !kind.Voice,v.Placeholder,animal+": placeholder only while its Voice slot is empty");
                    if(animal==EmberdeepAnimal.Sheep)continue;
                    var call=EmberdeepAnimalVoices.Call(animal);
                    Assert.That(call.Length/(float)EmberdeepAnimalVoices.Rate,Is.InRange(.2f,.6f),animal+" call length");
                    Assert.AreEqual(EmberdeepAnimalVoices.Peak,call.Max(x=>Mathf.Abs(x)),.002f,animal+" at the bleat's level");
                }
                Assert.IsNull(EmberdeepAnimalVoices.Call(EmberdeepAnimal.Sheep),"the sheep has its recorded bleat");
            }
            finally{Object.DestroyImmediate(go);}
        }

        // Headset check 2026-12-06: the sheep stood out. Every kind's call now plays at the bleat's loudness.
        [Test] public void EveryAnimalCallsAtTheSheepsLoudness()
        {
            var go=new GameObject("Animal loudness");
            try
            {
                var audio=go.AddComponent<EmberdeepSheepAudio>();
                float Of(AudioClip clip){var data=new float[clip.samples*clip.channels];clip.GetData(data,0);return EmberdeepSheepAudio.Loudness(data,clip.frequency);}
                float sheep=Of(audio.VoicesOf(EmberdeepAnimal.Sheep).Call);
                Assert.AreEqual(EmberdeepSheepAudio.CallLoudness,sheep,.3f,"CallLoudness is the bleat's own");
                foreach(var animal in All)
                {
                    var v=audio.VoicesOf(animal);
                    Assert.AreEqual(sheep,Of(v.Call),1.5f,animal+" call as loud as the bleat");
                    Assert.LessOrEqual(Mathf.Abs(Of(v.Short)-Of(audio.VoicesOf(EmberdeepAnimal.Sheep).Short)),3f,animal+" short call near the sheep's");
                    if(animal==EmberdeepAnimal.Sheep)continue; // the reference bleat plays as recorded
                    var data=new float[v.Call.samples];v.Call.GetData(data,0);
                    Assert.LessOrEqual(data.Max(x=>Mathf.Abs(x)),EmberdeepSheepAudio.LevelCeiling+.001f,animal+" never clips");
                }
            }
            finally{Object.DestroyImmediate(go);}
        }

        [Test] public void EveryAnimalStandsAtTheOldSheepSizeFacingThePlayerAndMovesItsRig()
        {
            var root=new GameObject("Animal sizes");
            try
            {
                var run=FireRun.CampScene(new Vector3[0],All.Select((_,i)=>new Vector3(i*2,0,0)).ToArray(),All);
                var view=root.AddComponent<EmberdeepSheepView>();view.Initialize(run);
                Assert.True(view.Authored);
                for(int i=0;i<All.Length;i++)
                {
                    Assert.AreEqual(All[i],view.KindOf(i));
                    Assert.That(view.HeightOf(i),Is.InRange(.7f,1.25f),All[i]+" height against the old sheep's .98");
                    var model=view.SheepRoot(i).GetChild(0);
                    Assert.AreEqual(-1,(model.localRotation*Vector3.forward).z,.01f,All[i]+": its head (+z in the FBX) faces -z, the player");
                    var body=view.BodyOf(i);
                    view.Preview(i,Move.IdleA,.1f);var idle=body.localRotation;
                    view.Preview(i,Move.Death,EmberdeepAnimalMotion.Seconds(Move.Death));
                    Assert.Greater(Quaternion.Angle(idle,body.localRotation),45,All[i]+" rolls over when lost");
                }
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
