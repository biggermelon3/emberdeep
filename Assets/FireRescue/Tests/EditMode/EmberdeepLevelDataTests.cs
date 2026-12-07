using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // LEVELDATA (2026-12-05): the levels are assets (EmberdeepLevelAsset, ordered by Resources/EmberdeepLevelOrder).
    //   - Parity with the code levels they were exported from: every board, the start of every fight and the level bot's
    //     runs (one player, nine players, both water paths) equal EmberdeepLevelParity.golden.txt, written from the code
    //     table before it was deleted. A level edited on purpose since (its fingerprint changed: the gym) stands down with
    //     Ignore, and so do the water paths (they run the whole campaign) once any level or the order changed.
    //   - The explicit board path builds exactly what the generators build (AutoBoard), on maps beyond the ten.
    //   - The order and every level validate; map text round-trips.
    public sealed class EmberdeepLevelDataTests
    {
        static string golden;
        static string Golden=>golden??=File.ReadAllText(EmberdeepLevelParity.GoldenPath).Replace("\r\n","\n");
        // export stage -> (id, fingerprint hash)
        static Dictionary<int,(string id,string hash)> Exported()
        {
            var map=new Dictionary<int,(string,string)>();
            foreach(var line in File.ReadAllLines(EmberdeepLevelParity.FingerprintPath))
            {
                var p=line.Split(' ');if(p.Length<3)continue;
                map[int.Parse(p[0])]=(p[1],p[2]);
            }
            return map;
        }
        static IEnumerable<int> ExportStages()=>Enumerable.Range(0,10);
        // The level exported at this stage, where it is now; Ignore when it is gone or was edited since.
        static int Unedited(int exportStage)
        {
            var e=Exported()[exportStage];var order=EmberdeepLevels.Order;
            int now=order.IndexOf(e.id);
            if(now<0)Assert.Ignore($"{e.id} is no longer in the campaign");
            if(EmberdeepLevelParity.Hash(order.Levels[now].Fingerprint())!=e.hash)Assert.Ignore($"{e.id} was edited since the export: parity with the code level no longer applies");
            return now;
        }

        [Test] public void TheOrderIsInResourcesAndEveryLevelValidates()
        {
            var order=Resources.Load<EmberdeepLevelOrder>(EmberdeepLevelOrder.ResourceName);
            Assert.NotNull(order,"Resources/"+EmberdeepLevelOrder.ResourceName);
            Assert.AreSame(order,EmberdeepLevelOrder.Default);
            Assert.IsEmpty(order.Validate(),string.Join("\n",order.Validate()));
            Assert.AreEqual(order.Levels.Count,EmberdeepLevels.Count);
            for(int i=0;i<order.Levels.Count;i++)
            {
                Assert.AreSame(order.Levels[i].Level,EmberdeepLevels.For(i),"the campaign plays the assets' cached levels");
                Assert.AreEqual(i,EmberdeepLevels.IndexOf(order.Levels[i].Id));
                Assert.True(order.Levels[i].Level.Explicit,"assets hold the whole board");
                Assert.IsNotEmpty(order.Levels[i].NameEn);Assert.IsNotEmpty(order.Levels[i].ChipEn);
            }
            Assert.AreEqual(1,order.Levels.Count(l=>l.Lesson==EmberdeepLesson.Palm),"one palm lesson");
        }

        [Test] public void EachLevelBuildsTheBoardTheCodeLevelBuilt([ValueSource(nameof(ExportStages))] int exportStage)
        {
            int stage=Unedited(exportStage);
            Assert.AreEqual(EmberdeepLevelParity.Section(Golden,"board "+exportStage),EmberdeepLevelParity.Board(stage));
        }
        [Test] public void EachLevelPlaysAsTheCodeLevelPlayed([ValueSource(nameof(ExportStages))] int exportStage)
        {
            int stage=Unedited(exportStage);
            Assert.AreEqual(EmberdeepLevelParity.Section(Golden,"bot "+exportStage),EmberdeepLevelParity.Bot(stage));
        }
        // ~15 s: 450 bot runs (campaign coins, then five nine-player spreads per level).
        [Test] public void TheWaterPathsAreTheCodeLevels()
        {
            var e=Exported();var order=EmberdeepLevels.Order;
            if(order.Levels.Count!=e.Count)Assert.Ignore("the campaign changed since the export");
            for(int i=0;i<e.Count;i++)
                if(order.Levels[i].Id!=e[i].id || EmberdeepLevelParity.Hash(order.Levels[i].Fingerprint())!=e[i].hash)
                    Assert.Ignore($"slot {i} changed since the export ({order.Levels[i].Id})");
            Assert.AreEqual(EmberdeepLevelParity.Section(Golden,"paths"),EmberdeepLevelParity.Paths());
        }

        // The gym's Measure par is the LV2 rule the code levels' pars came from (HEIGHTS2 2026-12-05 re-measure included).
        static int[] campaignCoins;
        [Test] public void MeasureParGivesEveryUneditedLevelItsPar([ValueSource(nameof(ExportStages))] int exportStage)
        {
            int stage=Unedited(exportStage);
            campaignCoins??=EmberdeepLevelBot.CampaignCoins();
            var m=EmberdeepLevelBot.MeasurePar(stage,null,campaignCoins);TestContext.WriteLine(m);
            Assert.AreEqual(EmberdeepLevels.For(stage).Par,m.Par,m.ToString());
            Assert.AreEqual(EmberdeepLevels.For(stage).Par,EmberdeepLevelTools.MeasurePar(EmberdeepLevels.Order.Levels[stage],-1,campaignCoins).Par,"from the asset");
        }

        // The explicit path (an asset's BoardTiles) builds what the generators build for the same map, on every generated
        // grid (all column / row parities) and a few odd maps: AutoBoard is a faithful export of today's rules.
        static IEnumerable<EmberdeepLevel> MapLevels()
        {
            for(int s=0;s<6;s++)yield return EmberdeepLevels.GeneratedGrid(s);
            yield return new EmberdeepLevel{Map=new[]{"  S S  "," F   T ","   ~   "," T   F "},RiverSide=-1};
            yield return new EmberdeepLevel{Map=new[]{"      S S      "," g   T   ~   ^ ","   G   H   ~   "," T   ,   .   F "},RiverSide=1};
        }
        [Test] public void AnExplicitBoardBuildsWhatTheGeneratorsBuild()
        {
            int n=0;
            foreach(var map in MapLevels())
            {
                var expl=new EmberdeepLevel{BoardTiles=EmberdeepHexBoard.AutoBoard(map),Homes=map.SheepHomes,FieldColumns=map.Columns,FieldLines=map.HalfRows,
                    FixedSeed=map.Seed,CabinSpots=map.CabinSpots,TreeCatch=map.TreeCatch,TreeBurn=map.TreeBurn,StartHeat=map.StartHeat,BurnLimit=map.BurnLimit,
                    Wind=map.Wind,Pieces=map.Pieces,Par=map.Par};
                Assert.True(expl.Explicit);
                CollectionAssert.AreEqual(map.Map,expl.Map,"map text round-trips");
                var a=EmberdeepHexBoard.For(map);var b=EmberdeepHexBoard.For(expl);string at="map "+n++;
                Assert.AreEqual(a.Tiles.Length,b.Tiles.Length,at);
                for(int i=0;i<a.Tiles.Length;i++)
                {
                    var x=a.Tiles[i];var y=b.Tiles[i];
                    Assert.AreEqual((x.Column,x.Row,x.Kind,x.Field,x.Position,x.Edge,x.OffBoard,x.Apron,x.Jut,x.Lift),(y.Column,y.Row,y.Kind,y.Field,y.Position,y.Edge,y.OffBoard,y.Apron,y.Jut,y.Lift),at+" tile "+i);
                }
                Assert.AreEqual(a.Fords.Length,b.Fords.Length,at);CollectionAssert.AreEqual(a.DecorSlots,b.DecorSlots,at);Assert.AreEqual(a.VaneAnchor,b.VaneAnchor,at);
                Assert.AreEqual(map.Trees.Select(t=>(t.Column,t.Row,t.Burning)),expl.Trees.Select(t=>(t.Column,t.Row,t.Burning)),at+" trees in the map's order");
                Assert.AreEqual(map.Grass.Select(t=>(t.At,t.Burning)),expl.Grass.Select(t=>(t.At,t.Burning)),at);
                CollectionAssert.AreEqual(map.Cabins,expl.Cabins,at);
            }
        }

        [Test] public void MapTextImportsAndExportsTheFieldAndTheFlock()
        {
            var asset=ScriptableObject.CreateInstance<EmberdeepLevelAsset>();
            try
            {
                var map=new[]{"    S   S    ","  S       S  "," T   F   T   ","   g   ~   ^ "," T   G   H   "};
                asset.ImportMap(map,1);
                CollectionAssert.AreEqual(map,asset.MapText(out var losses));Assert.IsEmpty(losses);
                Assert.AreEqual(6,asset.Columns);Assert.AreEqual(3,asset.FieldLines);Assert.AreEqual(4,asset.SheepHomes.Count);
                Assert.Greater(asset.Tiles.Count(t=>!t.Field),20,"a generated border");
                Assert.True(asset.Tiles.Any(t=>!t.Field && t.Kind==HexTileKind.River),"the side river (AutoRiverSide)");
                // Off-lane homes can't be written as map text: reported, not silently moved.
                asset.SheepHomes.Add(new Vector2(.1234f,9f));asset.Invalidate();
                asset.MapText(out losses);Assert.AreEqual(1,losses.Count,string.Join(";",losses));
                Assert.Throws<System.ArgumentException>(()=>asset.ImportMap(new[]{" X "},0),"a bad map changes nothing");
                Assert.AreEqual(6,asset.Columns);
            }
            finally{Object.DestroyImmediate(asset);}
        }

        // The generators as the gym uses them, on an exported level: AutoBorder + AutoHeights give back its board.
        [Test] public void AutoBorderAndAutoHeightsOnAnUneditedLevelChangeNothing([ValueSource(nameof(ExportStages))] int exportStage)
        {
            int stage=Unedited(exportStage);
            var copy=Object.Instantiate(EmberdeepLevels.Order.Levels[stage]);
            try
            {
                var before=copy.Tiles.ToArray();
                copy.AutoBorder();copy.AutoHeights();
                CollectionAssert.AreEqual(before,copy.Tiles);
            }
            finally{Object.DestroyImmediate(copy);}
        }

        // A level's zh name and chip print in the Caps face (ZCOOL XiaoWei, cut by build_fonts.py to Translations.tsv's zh
        // column): a new name needs its row in Translations.tsv and the fonts rebuilt (Docs/Emberdeep/LevelData.md).
        public const string CapsFontPath="Assets/FireRescue/Localization/Fonts/ZCOOLXiaoWei-Regular.ttf";
        [Test] public void EveryLevelsChineseTextHasItsGlyphs()
        {
            var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(CapsFontPath);Assert.NotNull(font);
            foreach(var a in EmberdeepLevels.Order.Levels)
                Assert.IsEmpty(a.MissingGlyphs(font),$"{a.NameEn}: {a.NameZh} / {a.ChipZh} (add the row to Translations.tsv, rerun build_fonts.py)");
            var tsv=File.ReadAllLines("Assets/FireRescue/Localization/Translations.tsv").Select(l=>l.Split('\t')).Where(p=>p.Length>=2).ToList();
            foreach(var a in EmberdeepLevels.Order.Levels)
            {
                if(!string.IsNullOrEmpty(a.NameZh))Assert.True(tsv.Any(p=>p[0]==a.NameEn && p[1]==a.NameZh),$"{a.NameEn} {a.NameZh}: a Translations.tsv row, so build_fonts.py keeps its glyphs");
                if(!string.IsNullOrEmpty(a.ChipZh))Assert.True(tsv.Any(p=>p[0]==a.ChipEn && p[1]==a.ChipZh),$"{a.ChipEn} {a.ChipZh}: a Translations.tsv row");
            }
            // And the game shows them: the zh phrases the localizer adds for the levels.
            var phrases=new Dictionary<string,string>(System.StringComparer.OrdinalIgnoreCase);
            EmberdeepLocalizedText.AddLevelPhrases(phrases,"zh-Hans");
            foreach(var a in EmberdeepLevels.Order.Levels)Assert.AreEqual(a.NameZh,phrases[a.NameEn]);
            phrases.Clear();EmberdeepLocalizedText.AddLevelPhrases(phrases,"en");Assert.IsEmpty(phrases);
        }

        // Owner item 6 (2026-12-06): no level name says "sheep" (the levels mix six animals). The two that did were renamed
        // for display only: the save keys on the id, so the ids stay.
        [Test] public void TheTwoSheepNamesAreGoneAndTheirIdsStay()
        {
            var levels=EmberdeepLevels.Order.Levels;
            var meadow=levels.Single(l=>l.Id=="sheep-meadow");var slope=levels.Single(l=>l.Id=="sheepfold");
            Assert.AreEqual("CLOVER MEADOW",meadow.NameEn);Assert.AreEqual("三叶草甸",meadow.NameZh);
            Assert.AreEqual("FERN SLOPE",slope.NameEn);Assert.AreEqual("蕨坡",slope.NameZh);
            Assert.AreEqual(0,EmberdeepLevels.IndexOf("sheep-meadow"),"still the first level");
            foreach(var a in levels){StringAssert.DoesNotContain("SHEEP",a.NameEn);StringAssert.DoesNotContain("羊",a.NameZh);}
            var tsv=File.ReadAllLines("Assets/FireRescue/Localization/Translations.tsv");
            Assert.False(tsv.Any(l=>l.StartsWith("SHEEP MEADOW\t") || l.StartsWith("SHEEPFOLD\t")),"the old rows are gone");
            CollectionAssert.Contains(tsv,"CLOVER MEADOW\t三叶草甸");CollectionAssert.Contains(tsv,"FERN SLOPE\t蕨坡");
            // Both languages: English shows the asset's name as is (no phrase), Chinese takes NameZh, in the title face.
            var zh=new Dictionary<string,string>(System.StringComparer.OrdinalIgnoreCase);EmberdeepLocalizedText.AddLevelPhrases(zh,"zh-Hans");
            Assert.AreEqual("三叶草甸",zh["CLOVER MEADOW"]);Assert.AreEqual("蕨坡",zh["FERN SLOPE"]);
            Assert.False(zh.ContainsKey("SHEEP MEADOW") || zh.ContainsKey("SHEEPFOLD"));
            var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(CapsFontPath);
            foreach(char c in "三叶草甸蕨坡")Assert.True(font.HasCharacter(c),$"ZCOOL XiaoWei has {c} (build_fonts.py)");
            // The string tables follow the TSV (EmberdeepLocalizationBuilder.BuildTables).
            string en=File.ReadAllText("Assets/FireRescue/Localization/Tables/EmberdeepUI_en.asset");
            StringAssert.Contains("m_Localized: CLOVER MEADOW",en);StringAssert.Contains("m_Localized: FERN SLOPE",en);
            StringAssert.DoesNotContain("SHEEP MEADOW",en);StringAssert.DoesNotContain("m_Localized: SHEEPFOLD",en);
        }

        [Test] public void ValidationNamesWhatIsWrong()
        {
            var asset=Object.Instantiate(EmberdeepLevels.Order.Levels[0]);
            try
            {
                Assert.IsEmpty(asset.Validate());
                asset.Tiles.Add(asset.Tiles[0]);asset.Towers=1;asset.TreeCatch=10.5f;
                var p=asset.Validate();
                Assert.True(p.Any(x=>x.Contains("two tiles")),string.Join(";",p));
                Assert.True(p.Any(x=>x.Contains("tower hints")),string.Join(";",p));
                Assert.True(p.Any(x=>x.Contains("whole seconds")),string.Join(";",p));
            }
            finally{Object.DestroyImmediate(asset);}
        }
    }
}
