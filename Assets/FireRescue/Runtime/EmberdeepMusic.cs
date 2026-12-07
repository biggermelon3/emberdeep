using UnityEngine;

namespace FireRescue
{
    // Background music (owner 2026-12-06): the camp menu plays "Minstrel Dance" (RandomMind, CC0), the levels "Thatched
    // Villagers" (Kevin MacLeod, CC BY 4.0) and the night finale with its credits "Enchanted Festival" (Matthew Pablo,
    // CC BY 3.0); both CC BY tracks are credited on the credits page. Each file is one seamless loop, played whole (the
    // menu and finale are the authors' loop versions; Thatched Villagers is cut to 97 bars at 95 bpm, Docs/Emberdeep/Music.md).
    // The owner asks for a track (Want, polled each frame; null = silence): a new track fades in on the second source while
    // the old one fades out. Volume = the track's level x fade x the MUSIC setting x the spirit's duck (the music ducks
    // under the voice as the effects do: EmberdeepAudioSettings.Ducking). Music ignores the listener (effects) volume.
    public sealed class EmberdeepMusic : MonoBehaviour
    {
        public const string MenuTrack="EmberdeepMusic/menu_minstrel_dance",LevelTrack="EmberdeepMusic/level_thatched_villagers",
            FinaleTrack="EmberdeepMusic/finale_enchanted_festival";
        // Balanced (owner 2026-12-06) on each loop's busier passages, the 90th percentile of its 3 s (short-term) loudness:
        // menu -11.7, levels -10.4, finale -11.1 LUFS (integrated -12.5/-12.4/-12.5: the level track swings more). The gains
        // bring all three to -22.2 LUFS there at full MUSIC (-24 at the .8 default), ~6 dB under the voice (-18 LUFS),
        // which the voice's duck widens while the spirit talks.
        public const float MenuGain=.30f,LevelGain=.258f,FinaleGain=.28f,FadeIn=1.5f,FadeOut=1.1f;
        public static float Gain(string track)=>track==LevelTrack?LevelGain:track==FinaleTrack?FinaleGain:MenuGain;
        public System.Func<string> Want;
        readonly AudioSource[] sources=new AudioSource[2];
        readonly string[] tracks=new string[2];
        readonly float[] fades=new float[2];
        string missing;

        public string Playing
        {
            get
            {
                int best=-1;
                for(int i=0;i<2;i++)if(tracks[i]!=null && sources[i] && sources[i].isPlaying && (best<0 || fades[i]>fades[best]))best=i;
                return best<0?null:tracks[best];
            }
        }
        public float Fade(string track){for(int i=0;i<2;i++)if(tracks[i]==track)return fades[i];return 0;}
        public float Volume(string track){for(int i=0;i<2;i++)if(tracks[i]==track && sources[i])return sources[i].volume;return 0;}

        void Awake()=>EnsureSources();
        // Also on the first Tick: edit-mode tests get no Awake.
        void EnsureSources()
        {
            if(sources[0])return;
            for(int i=0;i<2;i++)
            {
                var source=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;source.loop=true;source.spatialBlend=0;source.dopplerLevel=0;source.priority=0;
                source.bypassReverbZones=true;source.ignoreListenerVolume=true;source.volume=0;
                sources[i]=source;
            }
        }

        void Update()=>Tick(Time.unscaledDeltaTime);
        public void Tick(float dt)
        {
            EnsureSources();
            if(!(dt>=0) || float.IsInfinity(dt))dt=0;
            string want=Want?.Invoke();
            if(want!=null && want!=missing && tracks[0]!=want && tracks[1]!=want)Begin(want);
            for(int i=0;i<2;i++)
            {
                var source=sources[i];
                if(!source || tracks[i]==null)continue;
                bool on=tracks[i]==want;
                fades[i]=Mathf.MoveTowards(fades[i],on?1:0,dt/(on?FadeIn:FadeOut));
                if(!on && fades[i]<=0){source.Stop();source.clip=null;tracks[i]=null;source.volume=0;continue;}
                // Equal-power fades: the crossfade keeps its loudness through the middle.
                source.volume=Gain(tracks[i])*Mathf.Sin(fades[i]*Mathf.PI*.5f)*EmberdeepAudioSettings.Music*EmberdeepAudioSettings.Ducking;
            }
        }

        void Begin(string track)
        {
            var clip=Resources.Load<AudioClip>(track);
            if(!clip){missing=track;Debug.LogWarning("EMBERDEEP_MUSIC_MISSING "+track);return;}
            // The quieter source takes the new track (a track still fading out keeps its source).
            int i=fades[0]<=fades[1]?0:1;
            var source=sources[i];
            source.Stop();source.clip=clip;source.volume=0;source.time=0;source.Play();
            tracks[i]=track;fades[i]=0;
            Debug.Log("EMBERDEEP_MUSIC "+track);
        }
    }
}
