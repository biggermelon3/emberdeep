using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Localization.Settings;

namespace FireRescue
{
    // Adapter for the project's existing procedural TextMesh UI. Locale ownership,
    // table loading and font loading all belong to Unity Localization. Runtime
    // numeric strings keep their values; longest phrase matching handles names
    // embedded in HUD strings without modifying gameplay state or button commands.
    // Fonts by role (owner's pick, 2026-12-03; table EmberdeepFonts, built by EmberdeepLocalizationBuilder):
    //   Title - Amarante / ZCOOL XiaoWei: labels created through Title() (EMBERDEEP, the credits heading, the result
    //           and Plan banners, level-card numbers).
    //   Caps  - Marcellus SC / ZCOOL XiaoWei: all-caps words (buttons, small headings, level names).
    //   Text  - Alegreya / Noto Serif SC: anything with lowercase (hints, subtitles, captions, names) and figures
    //           without a capital (725, 0/5, 2.5, 100%): Marcellus' figures are old-style (100 reads IOO), Alegreya's
    //           digits are remapped to its lining set by build_fonts.py.
    // Caps vs Text comes from the English source, so a label keeps its face in every language. Titles are marked, not
    // measured: banners animate and fit their words, so a size rule flipped FOREST LOST and FIRE OUT between faces.
    [DefaultExecutionOrder(10000)]
    public sealed class EmberdeepLocalizedText : MonoBehaviour
    {
        public enum Role{Text,Caps,Title}
        static readonly HashSet<int> titles=new();
        // Marks a label as a title (Amarante / ZCOOL XiaoWei); returns it, so creators can wrap their Text(...) call.
        public static TextMesh Title(TextMesh text){if(text)titles.Add(text.GetInstanceID());return text;}
        public static bool IsTitle(TextMesh text)=>text && titles.Contains(text.GetInstanceID());
        // Labels that always read in one language, whatever the game's (a language's own name on Settings > LANGUAGE,
        // 2026-12-06): never phrase-matched, drawn in that language's face for the given role. Another language's faces
        // load the first time such a label shows (English play loads the Chinese faces only when Settings opens).
        static readonly Dictionary<int,(string Code,Role Role)> natives=new();
        public static TextMesh Native(TextMesh text,string localeCode,Role role){if(text)natives[text.GetInstanceID()]=(localeCode,role);return text;}
        public static bool IsNative(TextMesh text)=>text && natives.ContainsKey(text.GetInstanceID());
        sealed class NativeFaces {public AsyncOperationHandle<Font> Text,Caps;public bool Ready,Started;}
        readonly Dictionary<string,NativeFaces> nativeFaces=new();
        sealed class Label {public TextMesh Text;public string Source,Rendered;public int Revision=-1;public Role Role;}
        readonly Dictionary<TextMesh,Label> labels=new();
        readonly List<TextMesh> found=new();
        readonly Dictionary<string,string> phrases=new(System.StringComparer.OrdinalIgnoreCase);
        Regex expression;
        Font font,caps,title;
        float scanAt;
        int revision;
        Coroutine loading;
        AsyncOperationHandle<Font> fontHandle,capsHandle,titleHandle;
        public bool Ready {get;private set;}
        public string LocaleCode=>LocalizationSettings.SelectedLocale?LocalizationSettings.SelectedLocale.Identifier.Code:"";
        IEnumerator Start()
        {
            yield return LocalizationSettings.InitializationOperation;
            LocalizationSettings.SelectedLocaleChanged+=ChangeLocale;
            ChangeLocale(LocalizationSettings.SelectedLocale);
        }
        void ChangeLocale(Locale locale)
        {if(loading!=null)StopCoroutine(loading);loading=StartCoroutine(Load(locale));}
        IEnumerator Load(Locale locale)
        {
            Ready=false;
            Release();
            var english=LocalizationSettings.StringDatabase.GetTableAsync("EmberdeepUI",LocalizationSettings.AvailableLocales.GetLocale("en"));
            var translated=LocalizationSettings.StringDatabase.GetTableAsync("EmberdeepUI",locale);
            fontHandle=Face("ui.font",locale);capsHandle=Face("ui.font.caps",locale);titleHandle=Face("ui.font.title",locale);
            yield return english;yield return translated;yield return fontHandle;yield return capsHandle;yield return titleHandle;
            if(!english.Result || !translated.Result || !fontHandle.Result){Debug.LogError("Emberdeep localization tables or font missing");yield break;}
            phrases.Clear();
            if(locale.Identifier.Code!="en")foreach(var e in english.Result.Values)
            {
                var entry=translated.Result.GetEntry(e.KeyId);
                if(entry!=null && !string.IsNullOrEmpty(e.LocalizedValue))phrases[e.LocalizedValue]=entry.LocalizedValue;
            }
            AddLevelPhrases(phrases,locale.Identifier.Code);
            expression=phrases.Count==0?null:new Regex("(?<![A-Za-z])(?:"+string.Join("|",phrases.Keys.OrderByDescending(k=>k.Length).Select(Regex.Escape))+")(?![A-Za-z])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            font=fontHandle.Result;caps=capsHandle.Result?capsHandle.Result:font;title=titleHandle.Result?titleHandle.Result:caps;
            revision++;Ready=true;RefreshLabels();
        }
        // Level names and card chips come from the level assets (LEVELDATA 2026-12-05): in Chinese their NameZh / ChipZh take
        // the English phrase over the table's row (the rows stay: EMBERDEEP is the title too, TOWER / PUMP / FAN label the
        // upgrades). Phrases are global, so a chip's zh also renames that word elsewhere. New hanzi need the fonts rebuilt
        // (Docs/Emberdeep/LevelData.md, Localization).
        public static void AddLevelPhrases(Dictionary<string,string> into,string localeCode)
        {
            if(string.IsNullOrEmpty(localeCode) || !localeCode.StartsWith("zh"))return;
            foreach(var level in EmberdeepLevels.Stages)
            {
                if(!string.IsNullOrEmpty(level.Name) && !string.IsNullOrEmpty(level.NameZh))into[level.Name]=level.NameZh;
                if(!string.IsNullOrEmpty(level.Chip) && !string.IsNullOrEmpty(level.ChipZh))into[level.Chip]=level.ChipZh;
            }
        }
        static AsyncOperationHandle<Font> Face(string key,Locale locale)
            =>Addressables.ResourceManager.Acquire(LocalizationSettings.AssetDatabase.GetLocalizedAssetAsync<Font>("EmberdeepFonts",key,locale));
        void Release()
        {
            if(fontHandle.IsValid())Addressables.Release(fontHandle);
            if(capsHandle.IsValid())Addressables.Release(capsHandle);
            if(titleHandle.IsValid())Addressables.Release(titleHandle);
        }
        public Font FontFor(Role role)=>role==Role.Title?title:role==Role.Caps?caps:font;
        // Title when marked; Caps when the English source has a capital and no lowercase; otherwise Text (lowercase,
        // bare figures, or no Latin letter at all: the spirit's subtitle arrives already in Chinese).
        public static Role RoleOf(TextMesh text,string source)
        {
            if(IsTitle(text))return Role.Title;
            bool lower=false,capital=false;
            foreach(char c in source??""){if(c>='a' && c<='z')lower=true;else if(c>='A' && c<='Z')capital=true;}
            return capital && !lower?Role.Caps:Role.Text;
        }
        // Glyph size in the world (characterSize x fontSize x scale): the capture pass lists it per label.
        public static float Size(TextMesh text)=>text.characterSize*text.fontSize*Mathf.Abs(text.transform.lossyScale.y);
        public string Translate(string value)=>string.IsNullOrEmpty(value) || expression==null?value:expression.Replace(value,m=>phrases[m.Value]);
        void LateUpdate(){if(Ready)RefreshLabels(false);}
        public void RefreshLabels(bool rescan=true)
        {
            if(!Ready)return;
            if(rescan || Time.unscaledTime>=scanAt)
            {
                found.Clear();GetComponentsInChildren(true,found);
                foreach(var text in found)if(!labels.ContainsKey(text))labels.Add(text,new Label{Text=text});
                foreach(var key in labels.Keys.Where(k=>!k).ToArray())labels.Remove(key);
                scanAt=Time.unscaledTime+.25f;
            }
            foreach(var label in labels.Values)
            {
                var text=label.Text;if(!text)continue;
                if(text.text!=label.Rendered)label.Source=text.text;
                if(label.Revision==revision && text.text==label.Rendered)continue;
                if(natives.TryGetValue(text.GetInstanceID(),out var native))
                {
                    // Not loaded yet: keep trying each frame (the revision stays behind).
                    var own=NativeFace(native.Code,native.Role,text.gameObject.activeInHierarchy);if(!own)continue;
                    label.Revision=revision;label.Rendered=label.Source;label.Role=native.Role;
                    text.font=own;text.GetComponent<MeshRenderer>().sharedMaterial=own.material;
                    own.RequestCharactersInTexture(label.Rendered,text.fontSize,text.fontStyle);
                    text.text=label.Rendered;continue;
                }
                label.Revision=revision;label.Rendered=Translate(label.Source);
                label.Role=RoleOf(text,label.Source);var face=FontFor(label.Role);
                text.font=face;text.GetComponent<MeshRenderer>().sharedMaterial=face.material;
                face.RequestCharactersInTexture(label.Rendered,text.fontSize,text.fontStyle);
                text.text=label.Rendered;
            }
        }
        // A native label's face: the current language's own, or the other language's once loaded (null until then; the
        // load starts the first time the label is on show).
        Font NativeFace(string code,Role role,bool showing)
        {
            if(code==LocaleCode)return FontFor(role);
            if(!nativeFaces.TryGetValue(code,out var faces))nativeFaces[code]=faces=new NativeFaces();
            if(faces.Ready)return role==Role.Text || !faces.Caps.Result?faces.Text.Result:faces.Caps.Result;
            if(showing && !faces.Started){faces.Started=true;StartCoroutine(LoadNative(code,faces));}
            return null;
        }
        IEnumerator LoadNative(string code,NativeFaces faces)
        {
            var locale=LocalizationSettings.AvailableLocales.GetLocale(code);
            if(!locale){Debug.LogError("Emberdeep localization: no locale "+code+" for a native label");yield break;}
            faces.Text=Face("ui.font",locale);faces.Caps=Face("ui.font.caps",locale);
            yield return faces.Text;yield return faces.Caps;
            faces.Ready=faces.Text.Result;
            if(!faces.Ready)Debug.LogError("Emberdeep localization: font for "+code+" missing");
        }
        void OnDestroy()
        {
            LocalizationSettings.SelectedLocaleChanged-=ChangeLocale;Release();
            foreach(var faces in nativeFaces.Values)
            {
                if(faces.Text.IsValid())Addressables.Release(faces.Text);
                if(faces.Caps.IsValid())Addressables.Release(faces.Caps);
            }
            nativeFaces.Clear();
        }
    }
}
