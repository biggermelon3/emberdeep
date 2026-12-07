using UnityEngine;

namespace FireRescue
{
    // Placeholder calls for an animal whose Voice slot is empty (EmberdeepAnimalKit): a short cartoon call synthesized from a
    // pulse source through a few formant resonators, mono at Rate, at the sheep bleat's peak (Peak). EmberdeepSheepAudio
    // bakes them exactly like a recorded call. Since 2026-12-05 every animal has a recorded call in its kit slot
    // (Art/Animals/<Kind>/<Kind>_Call.wav); these only play when a slot is emptied.
    //   Hog: two nasal grunts, "oink-oink".  Jackrabbit: two quick squeaks.  Bear: a cub's huffy "hrrm".
    //   Deer: a fawn's bleat with a little vibrato.  Raccoon: a fast chitter.
    public static class EmberdeepAnimalVoices
    {
        public const int Rate=22050;
        // The sheep bleat's peak (-24 dBFS): the flock audio's volumes are tuned on it, and the recorded calls match its loudness.
        public const float Peak=.063f;
        public static float[] Call(EmberdeepAnimal animal)
        {
            switch(animal)
            {
                case EmberdeepAnimal.Hog:
                {
                    var call=new float[Seconds(.42f)];
                    Add(call,Grunt(.15f,215,150,.12f),0,1);
                    Add(call,Grunt(.17f,190,128,.10f),.21f,.85f);
                    return Finish(call);
                }
                case EmberdeepAnimal.Jackrabbit:
                {
                    var call=new float[Seconds(.28f)];
                    Add(call,Squeak(.085f,1550,2350,1900),0,1);
                    Add(call,Squeak(.10f,1750,2600,2050),.14f,.9f);
                    return Finish(call);
                }
                case EmberdeepAnimal.Bear:
                {
                    float d=.52f;int n=Seconds(d);var src=new float[n];uint seed=4211;float phase=0;
                    for(int i=0;i<n;i++)
                    {
                        float t=i/(float)Rate,u=t/d;
                        float f=Mathf.Lerp(98,78,u)*(1+.04f*Mathf.Sin(2*Mathf.PI*5*t));
                        phase+=f/Rate;
                        float rough=.62f+.38f*Mathf.Sin(2*Mathf.PI*27*t);
                        src[i]=((2*(phase%1)-1)*.75f*rough+Noise(ref seed)*.45f)*Envelope(t,d,.05f,.22f)*(1-.25f*u);
                    }
                    return Finish(Formants(src,(380,3,1f),(820,4,.7f),(2300,6,.18f)));
                }
                case EmberdeepAnimal.Deer:
                {
                    float d=.4f;int n=Seconds(d);var src=new float[n];uint seed=877;float phase=0;
                    for(int i=0;i<n;i++)
                    {
                        float t=i/(float)Rate,u=t/d;
                        float f=(u<.3f?Mathf.Lerp(500,610,u/.3f):Mathf.Lerp(610,470,(u-.3f)/.7f))*(1+.045f*Mathf.Sin(2*Mathf.PI*7.5f*t)*Mathf.Clamp01(u*3));
                        phase+=f/Rate;
                        src[i]=((2*(phase%1)-1)+Noise(ref seed)*.08f)*Envelope(t,d,.025f,.12f);
                    }
                    return Finish(Formants(src,(720,5,1f),(1750,7,.65f),(2900,9,.3f)));
                }
                case EmberdeepAnimal.Raccoon:
                {
                    var call=new float[Seconds(.46f)];
                    for(int k=0;k<7;k++)Add(call,Chirp(.034f,1150+60*(k%3),1350+90*(k%2),(uint)(k*31+7)),k*.06f,1-k*.06f);
                    return Finish(call);
                }
                default: return null; // the sheep has its recorded bleat
            }
        }
        static int Seconds(float s)=>Mathf.Max(1,Mathf.RoundToInt(s*Rate));
        // Fast attack, short release, linear in between.
        static float Envelope(float t,float d,float attack,float release)=>Mathf.Clamp01(t/attack)*Mathf.Clamp01((d-t)/release);
        static float Noise(ref uint s){s^=s<<13;s^=s>>17;s^=s<<5;return (s>>8)/8388607.5f-1;}
        static float[] Grunt(float d,float from,float to,float snort)
        {
            int n=Seconds(d);var src=new float[n];uint seed=99;float phase=0;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)Rate,u=t/d;
                phase+=Mathf.Lerp(from,to,u*u)/Rate;
                float pulse=Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI*(phase%1))),6)*2-.6f; // narrow glottal pulses
                src[i]=(pulse*.8f+Noise(ref seed)*(.12f+(t<snort?.5f*(1-t/snort):0)))*Envelope(t,d,.012f,.05f);
            }
            return Formants(src,(520,4,1f),(1150,6,.75f),(2500,8,.25f));
        }
        static float[] Squeak(float d,float from,float peak,float to)
        {
            int n=Seconds(d);var s=new float[n];float phase=0;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)Rate,u=t/d;
                float f=u<.4f?Mathf.Lerp(from,peak,u/.4f):Mathf.Lerp(peak,to,(u-.4f)/.6f);
                phase+=f/Rate;float w=2*Mathf.PI*phase;
                s[i]=(Mathf.Sin(w)+.22f*Mathf.Sin(2*w))*Envelope(t,d,.008f,.03f);
            }
            return s;
        }
        static float[] Chirp(float d,float from,float to,uint seed)
        {
            int n=Seconds(d);var src=new float[n];float phase=0;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)Rate,u=t/d;
                phase+=Mathf.Lerp(from,to,Mathf.Sin(Mathf.PI*u))/Rate;
                src[i]=(Mathf.Sin(2*Mathf.PI*phase)*.7f+Noise(ref seed)*.35f)*Mathf.Sin(Mathf.PI*u);
            }
            return Formants(src,(1300,3,1f),(2400,5,.5f));
        }
        static void Add(float[] into,float[] part,float at,float gain)
        {
            int start=Mathf.RoundToInt(at*Rate);
            for(int i=0;i<part.Length && start+i<into.Length;i++)into[start+i]+=part[i]*gain;
        }
        // Parallel band-pass resonators (RBJ, constant 0 dB peak), each with a gain.
        static float[] Formants(float[] src,params (float f,float q,float gain)[] bands)
        {
            var o=new float[src.Length];
            foreach(var b in bands)
            {
                float w=2*Mathf.PI*b.f/Rate,alpha=Mathf.Sin(w)/(2*b.q),a0=1+alpha;
                float b0=alpha/a0,b2=-alpha/a0,a1=-2*Mathf.Cos(w)/a0,a2=(1-alpha)/a0;
                float x1=0,x2=0,y1=0,y2=0;
                for(int i=0;i<src.Length;i++)
                {
                    float x=src[i],y=b0*x+b2*x2-a1*y1-a2*y2;
                    x2=x1;x1=x;y2=y1;y1=y;o[i]+=y*b.gain;
                }
            }
            return o;
        }
        static float[] Finish(float[] s)
        {
            float peak=0;foreach(var v in s)peak=Mathf.Max(peak,Mathf.Abs(v));
            if(peak>1e-5f)for(int i=0;i<s.Length;i++)s[i]*=Peak/peak;
            int fade=Mathf.Min(s.Length/4,Seconds(.01f));
            for(int i=0;i<fade;i++)s[s.Length-1-i]*=i/(float)fade;
            return s;
        }
    }
}
