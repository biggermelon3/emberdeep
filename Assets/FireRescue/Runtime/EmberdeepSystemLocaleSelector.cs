using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace FireRescue
{
    // The start's language: the player's Settings pick (EmberdeepLanguage), else the headset's language. Second in the
    // startup selector list, after the -language= command line.
    [Serializable]
    public sealed class EmberdeepSystemLocaleSelector : IStartupLocaleSelector
    {
        public static string Code(SystemLanguage language)=>language==SystemLanguage.Chinese || language==SystemLanguage.ChineseSimplified
            || language==SystemLanguage.ChineseTraditional?"zh-Hans":"en";
        public Locale GetStartupLocale(ILocalesProvider locales)=>locales.GetLocale(new LocaleIdentifier(EmberdeepLanguage.StartupCode(Application.systemLanguage)));
    }
}
