using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace FireRescue.Editor
{
    public static class EmberdeepLocalizationBuilder
    {
        const string Root="Assets/FireRescue/Localization";
        // Batch entry point: Unity.exe -executeMethod FireRescue.Editor.EmberdeepLocalizationBuilder.RebuildTables
        public static void RebuildTables()=>Debug.Log("Emberdeep localization rows: "+BuildTables());
        public static int BuildTables()
        {
            var settings=LocalizationEditorSettings.ActiveLocalizationSettings;
            if(!settings)
            {
                settings=ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings,Root+"/EmberdeepLocalization.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings=settings;
            }
            foreach(var code in new[]{"en","zh-Hans"})
            {
                if(LocalizationEditorSettings.GetLocales().Any(l=>l.Identifier.Code==code))continue;
                var locale=Locale.CreateLocale(code);AssetDatabase.CreateAsset(locale,Root+"/"+code+".asset");LocalizationEditorSettings.AddLocale(locale);
            }
            // One settings asset serves every game in the project. Emberdeep's rule picks the language (it always
            // answers, so the two after it are only a net); the command-line override, the system selector, the
            // English net and fallback are what Shape of Memory was built against (MemoryTextTests).
            var selectors=settings.GetStartupLocaleSelectors();selectors.Clear();
            selectors.Add(new CommandLineLocaleSelector());selectors.Add(new EmberdeepSystemLocaleSelector());
            selectors.Add(new SystemLocaleSelector());selectors.Add(new SpecificLocaleSelector{LocaleId=new LocaleIdentifier("en")});
            settings.GetStringDatabase().UseFallback=true;settings.GetAssetDatabase().UseFallback=true;
            EditorUtility.SetDirty(settings);
            Directory.CreateDirectory(Root+"/Tables");AssetDatabase.Refresh();
            var collection=LocalizationEditorSettings.GetStringTableCollection("EmberdeepUI")
                ??LocalizationEditorSettings.CreateStringTableCollection("EmberdeepUI",Root+"/Tables");
            int count=0;var keys=new System.Collections.Generic.HashSet<string>();
            foreach(var line in File.ReadAllLines(Root+"/Translations.tsv"))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                var values=line.Split('\t');if(values.Length!=2)throw new InvalidOperationException("Invalid translation row: "+line);
                string en=values[0].Replace("\\n","\n"),zh=values[1].Replace("\\n","\n");
                string key="ui."+BitConverter.ToString(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(en))).Replace("-","").Substring(0,16).ToLowerInvariant();
                foreach(var table in collection.StringTables)
                {
                    var entry=table.GetEntry(key)??table.AddEntry(key,"");entry.Value=table.LocaleIdentifier.Code=="zh-Hans"?zh:en;
                    EditorUtility.SetDirty(table);
                }
                keys.Add(key);count++;
            }
            // The TSV is the source of truth: entries whose row was removed or rewritten leave the tables too, so a stale
            // English phrase can no longer match at runtime.
            foreach(var stale in collection.SharedData.Entries.Select(e=>e.Key).Where(k=>!keys.Contains(k)).ToArray())
                collection.RemoveEntry(stale);
            var fonts=LocalizationEditorSettings.GetAssetTableCollection("EmberdeepFonts")
                ??LocalizationEditorSettings.CreateAssetTableCollection("EmberdeepFonts",Root+"/Tables");
            // Owner's font pick, 2026-12-03 (files from .agents/local/tools/emberdeep-fonts/build_fonts.py):
            // text / caps / title faces per language; EmberdeepLocalizedText picks one per label.
            foreach(var table in fonts.AssetTables)
            {
                bool zh=table.LocaleIdentifier.Code=="zh-Hans";
                foreach(var (key,file) in new[]{("ui.font",zh?"NotoSerifSC-Regular.ttf":"Alegreya-Regular.ttf"),
                    ("ui.font.caps",zh?"ZCOOLXiaoWei-Regular.ttf":"MarcellusSC-Regular.ttf"),
                    ("ui.font.title",zh?"ZCOOLXiaoWei-Regular.ttf":"Amarante-Regular.ttf")})
                {
                    var font=AssetDatabase.LoadAssetAtPath<Font>(Root+"/Fonts/"+file);
                    if(!font)throw new InvalidOperationException("Missing font "+file);
                    // Drop the old face first, so Addressables forgets a font no table uses any more.
                    if(table.GetEntry(key)!=null && table.GetEntry(key).Guid!=AssetDatabase.AssetPathToGUID(Root+"/Fonts/"+file))
                        fonts.RemoveAssetFromTable(table,key);
                    fonts.AddAssetToTable(table,key,font);
                }
                EditorUtility.SetDirty(table);
            }
            EditorUtility.SetDirty(collection);EditorUtility.SetDirty(collection.SharedData);
            EditorUtility.SetDirty(fonts);EditorUtility.SetDirty(fonts.SharedData);
            LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(null,collection);
            LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(null,fonts);
            AssetDatabase.SaveAssets();return count;
        }
    }
}
