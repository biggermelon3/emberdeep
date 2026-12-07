using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FireRescue.Tests
{
    // Fonts (owner's pick, 2026-12-03): Amarante titles, Marcellus SC caps, Alegreya text; ZCOOL XiaoWei titles and caps
    // and Noto Serif SC text in Chinese. XiaoWei is cut down to the characters Translations.tsv prints, so a new Chinese
    // row fails here until .agents/local/tools/emberdeep-fonts/build_fonts.py runs again.
    public sealed class EmberdeepFontTests
    {
        const string Root="Assets/FireRescue/Localization/";
        static Font Face(string file)
        {
            var font=AssetDatabase.LoadAssetAtPath<Font>(Root+"Fonts/"+file);Assert.NotNull(font,file);Assert.IsTrue(font.dynamic,file+" is dynamic");
            return font;
        }
        static string[][] Rows()=>File.ReadAllLines(Root+"Translations.tsv").Where(l=>!string.IsNullOrWhiteSpace(l)).Select(l=>l.Split('\t')).ToArray();

        [Test] public void EveryTranslationPrintsInEachFaceItCanUse()
        {
            var english=new[]{Face("Amarante-Regular.ttf"),Face("MarcellusSC-Regular.ttf"),Face("Alegreya-Regular.ttf")};
            var chinese=new[]{Face("ZCOOLXiaoWei-Regular.ttf"),Face("NotoSerifSC-Regular.ttf")};
            var missing=new System.Collections.Generic.List<string>();
            foreach(var row in Rows())
            {
                foreach(char c in row[0].Replace("\\n",""))foreach(var f in english)if(!char.IsWhiteSpace(c) && !f.HasCharacter(c))missing.Add(f.name+" '"+c+"' in "+row[0]);
                foreach(char c in row[1].Replace("\\n",""))foreach(var f in chinese)if(!char.IsWhiteSpace(c) && !f.HasCharacter(c))missing.Add(f.name+" '"+c+"' in "+row[1]);
            }
            Assert.IsEmpty(missing.Distinct().Take(20).ToList(),"Missing glyphs (rerun build_fonts.py for new Chinese rows)");
        }

        // Settings > LANGUAGE draws the Chinese option's name in the Chinese caps face in both languages (build_fonts.py
        // NATIVE_NAMES), and ENGLISH in the English caps face.
        [Test] public void LanguageNamesPrintInTheirOwnCapsFace()
        {
            var xiaowei=Face("ZCOOLXiaoWei-Regular.ttf");
            foreach(char c in EmberdeepCamp.ChineseName)Assert.IsTrue(xiaowei.HasCharacter(c),"ZCOOL XiaoWei '"+c+"' (rerun build_fonts.py)");
            var marcellus=Face("MarcellusSC-Regular.ttf");foreach(char c in "ENGLISH")Assert.IsTrue(marcellus.HasCharacter(c));
            Assert.IsFalse(Rows().Any(r=>r[0].Trim().ToUpperInvariant()=="ENGLISH"),"ENGLISH has no row: it reads ENGLISH in Chinese too");
        }

        [Test] public void RolesComeFromTheEnglishSourceAndTitleMarks()
        {
            var go=new GameObject("Role probe");
            try
            {
                var text=go.AddComponent<TextMesh>();
                Assert.AreEqual(EmberdeepLocalizedText.Role.Caps,EmberdeepLocalizedText.RoleOf(text,"NEW GAME"));
                Assert.AreEqual(EmberdeepLocalizedText.Role.Caps,EmberdeepLocalizedText.RoleOf(text,"STAGE 4"));
                Assert.AreEqual(EmberdeepLocalizedText.Role.Text,EmberdeepLocalizedText.RoleOf(text,"Point at a button and pinch"));
                Assert.AreEqual(EmberdeepLocalizedText.Role.Text,EmberdeepLocalizedText.RoleOf(text,"18 cm"));
                // Bare figures use the text face: Marcellus SC's figures are old-style (100 reads IOO).
                Assert.AreEqual(EmberdeepLocalizedText.Role.Text,EmberdeepLocalizedText.RoleOf(text,"100%"));
                Assert.AreEqual(EmberdeepLocalizedText.Role.Text,EmberdeepLocalizedText.RoleOf(text,"0/5"));
                // The spirit's subtitle arrives already in Chinese.
                Assert.AreEqual(EmberdeepLocalizedText.Role.Text,EmberdeepLocalizedText.RoleOf(text,"嗯……哦，明白了。"));
                Assert.AreSame(text,EmberdeepLocalizedText.Title(text));
                Assert.AreEqual(EmberdeepLocalizedText.Role.Title,EmberdeepLocalizedText.RoleOf(text,"FOREST SAVED"));
            }
            finally{Object.DestroyImmediate(go);}
        }

        [Test] public void AlegreyaPrintsLiningFigures()
        {
            // build_fonts.py maps 0-9 to Alegreya's lining set: every digit as tall as the others, none dipping below.
            var font=Face("Alegreya-Regular.ttf");font.RequestCharactersInTexture("0123456789x",64);
            Assert.IsTrue(font.GetCharacterInfo('x',out var x,64));
            foreach(char c in "0123456789")
            {
                Assert.IsTrue(font.GetCharacterInfo(c,out var info,64),c.ToString());
                Assert.Greater(info.maxY,x.maxY*1.15f,c+" is taller than x (lining, not old-style)");
                Assert.GreaterOrEqual(info.minY,-2,c+" sits on the baseline");
            }
        }
    }
}
