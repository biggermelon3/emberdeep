using UnityEngine;

namespace FireRescue
{
    // Rain Fan spray sound (ember-fan 2026-12-03). PLACEHOLDER, synthesized like the other Emberdeep sounds (the owner
    // brings recorded audio later, LoopSpec §3.8): an airy hiss with a patter of droplets, layered over FireFeedback's flow
    // loop (which plays its Fan pitch while the fan sprays). One looping voice, built once; nothing allocates while playing.
    public sealed class EmberdeepFanAudio : MonoBehaviour
    {
        public const int SampleRate=22050;
        public const float LoopSeconds=2f,Volume=.14f,FadeInSeconds=.12f,FadeOutSeconds=.22f;
        AudioSource voice;AudioClip clip;
        public bool Playing=>voice && voice.isPlaying;
        public float CurrentVolume=>voice?voice.volume:0;
        public AudioClip Clip=>clip;

        public void Initialize()
        {
            if(voice)return;
            clip=Synthesize();
            var go=new GameObject("Rain fan spray");go.transform.SetParent(transform,false);
            voice=go.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.loop=true;voice.clip=clip;voice.spatialBlend=0;voice.volume=0;voice.priority=150;voice.dopplerLevel=0;
        }
        public void Tick(bool spraying,float dt)
        {
            if(!voice)return;
            dt=float.IsFinite(dt)?Mathf.Clamp(dt,0,.1f):0;
            float target=spraying?Volume:0;
            voice.volume=Mathf.MoveTowards(voice.volume,target,dt*Volume/(spraying?FadeInSeconds:FadeOutSeconds));
            if(voice.volume>.001f){if(!voice.isPlaying)voice.Play();}
            else if(voice.isPlaying)voice.Stop();
        }
        public void Silence(){if(voice){voice.Stop();voice.volume=0;}}
        void OnDestroy(){if(clip)Destroy(clip);}

        // Deterministic (fixed seed). The last CrossfadeSeconds are blended into the start, so the loop has no seam.
        public static AudioClip Synthesize()
        {
            const float CrossfadeSeconds=.15f;
            int n=Mathf.RoundToInt(LoopSeconds*SampleRate),fade=Mathf.RoundToInt(CrossfadeSeconds*SampleRate);
            var raw=new float[n+fade];var rng=new System.Random(20261203);
            float Noise()=>(float)(rng.NextDouble()*2-1);
            // Hiss: white noise through a one-pole high-pass (airy, ~1.5 kHz up) and a gentle low-pass, with a slow flutter.
            float hp=0,lastIn=0,lp=0;
            for(int i=0;i<raw.Length;i++)
            {
                float x=Noise();hp=.86f*(hp+x-lastIn);lastIn=x;lp+=.55f*(hp-lp);
                float t=i/(float)SampleRate;
                float flutter=.78f+.14f*Mathf.Sin(2*Mathf.PI*1.3f*t)+.08f*Mathf.Sin(2*Mathf.PI*3.7f*t+1.1f);
                raw[i]=lp*.42f*flutter;
            }
            // Patter: ~90 droplets a second, each a short decaying blip at 1.4-4.2 kHz.
            int drops=Mathf.RoundToInt(raw.Length/(float)SampleRate*90);
            for(int d=0;d<drops;d++)
            {
                int start=rng.Next(raw.Length);float freq=1400+(float)rng.NextDouble()*2800,amp=.06f+(float)rng.NextDouble()*.14f;
                int length=Mathf.RoundToInt(SampleRate*(.006f+(float)rng.NextDouble()*.012f));
                for(int j=0;j<length && start+j<raw.Length;j++)
                {
                    float u=j/(float)length;
                    raw[start+j]+=amp*Mathf.Sin(2*Mathf.PI*freq*j/SampleRate)*(1-u)*(1-u);
                }
            }
            var data=new float[n];
            for(int i=0;i<n;i++)data[i]=raw[i];
            for(int i=0;i<fade;i++){float w=i/(float)fade;data[i]=raw[i]*w+raw[n+i]*(1-w);}
            float peak=0;foreach(var v in data)peak=Mathf.Max(peak,Mathf.Abs(v));
            if(peak>0)for(int i=0;i<n;i++)data[i]*=.9f/peak;
            var result=AudioClip.Create("Rain fan spray (placeholder)",n,1,SampleRate,false);result.SetData(data,0);return result;
        }
    }
}
