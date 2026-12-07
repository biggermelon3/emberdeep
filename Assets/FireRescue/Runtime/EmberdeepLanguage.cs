using System;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FireRescue
{
    // The player's language (owner 2026-12-06): Settings > LANGUAGE picks ENGLISH or 中文 and the game switches at once.
    // The pick is stored in PlayerPrefs and wins at the next start (EmberdeepSystemLocaleSelector reads it before the
    // headset's language). With no pick stored, the game follows the headset: Chinese (any script) -> zh-Hans, else en.
    public static class EmberdeepLanguage
    {
        public const string PrefsKey="Emberdeep.Language";
        public const string English="en",Chinese="zh-Hans";
        public static event Action Changed;
        // The stored pick, or "" when the player never chose (follow the headset).
        public static string Stored{get{var s=PlayerPrefs.GetString(PrefsKey,"");return s==English || s==Chinese?s:"";}}
        // The locale code a start picks: the stored pick, else the headset's language.
        public static string StartupCode(SystemLanguage system){var s=Stored;return s.Length>0?s:EmberdeepSystemLocaleSelector.Code(system);}
        // The language showing now (the startup choice until Localization has initialized).
        public static string Current
        {
            get
            {
                if(LocalizationSettings.HasSettings && LocalizationSettings.InitializationOperation.IsDone && LocalizationSettings.SelectedLocale)
                    return LocalizationSettings.SelectedLocale.Identifier.Code;
                return StartupCode(Application.systemLanguage);
            }
        }
        public static bool IsChinese=>Current.StartsWith("zh",StringComparison.Ordinal);
        // Stores the pick and switches the game to it (every localized label follows SelectedLocaleChanged).
        public static void Set(string code)
        {
            if(code!=English && code!=Chinese)return;
            PlayerPrefs.SetString(PrefsKey,code);PlayerPrefs.Save();
            if(LocalizationSettings.HasSettings && LocalizationSettings.InitializationOperation.IsDone)
            {
                var locale=LocalizationSettings.AvailableLocales.GetLocale(code);
                if(locale && LocalizationSettings.SelectedLocale!=locale)LocalizationSettings.SelectedLocale=locale;
            }
            Changed?.Invoke();
        }
        // Back to following the headset (tests; no UI for it: picking the headset's language is the same thing).
        public static void Forget(){PlayerPrefs.DeleteKey(PrefsKey);PlayerPrefs.Save();Changed?.Invoke();}
    }
}
