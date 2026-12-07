using UnityEngine;

namespace FireRescue
{
    // A sheep that catches fire gives one distinct alarm (ignite whoosh + "baa-BAA!"). After that it only
    // reminds now and then, through ONE voice shared by the whole flock, so a burning flock never becomes a
    // chorus. Calm sheep are near-silent. Fire/calm scheduling runs on the domain clock and stops with
    // gameplay; a pet is an event and plays at once.
    // Animals (owner 2026-12-05, EmberdeepAnimalKit): every kind has its own voice set, baked once per kind the first time
    // it is needed, from its kit Voice (the sheep: the shared CC0 bleat; an empty slot: EmberdeepAnimalVoices' synthesized
    // placeholder call) exactly as the sheep's from its bleat. A filled Alarm or Pet slot plays as is. The flock still
    // speaks with ONE voice; it says the speaking animal's own call.
    public sealed class EmberdeepSheepAudio : MonoBehaviour
    {
        // Catching fire: one alarm. A second sheep igniting inside the flock gap skips straight to reminders.
        public const float AlarmVolume=.22f,AlarmPitch=1.14f,AlarmFlockGap=5f,AlarmRepeatPerSheep=6f;
        // Still burning: sparse reminders, several seconds per sheep, one voice for the flock.
        public const float FirstReminder=5.4f,ReminderInterval=5.6f,ReminderJitter=.4f,ReminderFlockGap=5.2f;
        public const float ReminderVolume=.13f,ReminderPitch=1.12f,PitchJitter=.12f,VolumeJitter=.2f;
        // Not burning: one quiet bleat for the whole flock every so often.
        public const float CalmInterval=26f,CalmJitter=10f,CalmVolume=.05f,CalmPitch=1.08f;
        // Petting: a boing at take-off, then a happy bleat. Pitch varies a little per pet.
        public const float PetVolume=.3f,PetPitchJitter=.07f;
        // Baked variants: a short reminder (first 70%) and the alarm's double bleat.
        const float ShortFraction=.7f,AlarmSecondBleatAt=.25f,AlarmSecondBleatRatio=1.15f,PetBleatAt=.11f,PetBleatRatio=1.28f;
        const int SampleRate=22050;

        FireRun run;
        AudioSource voice,pet;
        // One kind's baked clips: its call, a short call, catching fire, the river cheer, the pet.
        public sealed class Voices { public AudioClip Call,Short,Alarm,Cheer,Pet; public bool Placeholder; }
        readonly System.Collections.Generic.Dictionary<EmberdeepAnimal,Voices> voices=new();
        float nextCheer;
        int firstCheerer=-1;
        public int CheersPlayed {get;private set;}
        readonly System.Collections.Generic.List<AudioClip> baked=new();
        float[] nextReminder,lastAlarm;
        bool[] burning;
        float lastClock,flockGap,alarmGap,calmNext,clock,busyUntil;
        int speaker=-1;
        readonly System.Random random=new(7241);
        public int Speaker=>speaker;
        // What has played so far (tests, tuning logs).
        public int AlarmsPlayed {get;private set;}
        public int RemindersPlayed {get;private set;}
        public int CalmPlayed {get;private set;}
        public int PetsPlayed {get;private set;}
        // The sheep's (tests); VoicesOf for the others.
        public AudioClip AlarmClip=>VoicesOf(EmberdeepAnimal.Sheep).Alarm;
        public AudioClip PetClip=>VoicesOf(EmberdeepAnimal.Sheep).Pet;

        public void Initialize(FireRun source)
        {
            InitializeVoices();
            run=source;int n=run.Animals.Length;
            nextReminder=new float[n];lastAlarm=new float[n];burning=new bool[n];
            for(int i=0;i<n;i++)lastAlarm[i]=-AlarmRepeatPerSheep;
            calmNext=CalmInterval*.5f+Jitter(CalmJitter);
        }
        // Pet sounds only, for animals outside a fire run (camp).
        public void InitializeVoices()
        {
            if(voice)return;
            VoicesOf(EmberdeepAnimal.Sheep);
            voice=Voice("Flock voice");pet=Voice("Pet voice");
        }
        // A kind's voice set, baked on first use.
        public Voices VoicesOf(EmberdeepAnimal kind)
        {
            if(voices.TryGetValue(kind,out var v))return v;
            EmberdeepAnimalKit.Kind entry=null;
            var kit=EmberdeepAnimalKit.Load();
            if(kit && kit.Kinds!=null)foreach(var k in kit.Kinds)if(k!=null && k.Animal==kind){entry=k;break;}
            var call=entry!=null?entry.Voice:null;
            if(!call && kind==EmberdeepAnimal.Sheep)call=Resources.Load<AudioClip>("EmberdeepSheepBleat");
            v=new Voices();string name=kind.ToString();
            float[] source=Samples(call,out int rate);
            if(source==null && !call){source=EmberdeepAnimalVoices.Call(kind);rate=EmberdeepAnimalVoices.Rate;v.Placeholder=source!=null;}
            bool leveled=source!=null && call && kind!=EmberdeepAnimal.Sheep && Level(source,rate);
            if(source!=null)
            {
                v.Call=call && !leveled?call:Bake(name+(call?" call":" call (placeholder)"),source,rate);
                v.Short=Bake(name+" call short",Mix(rate,(Resample(source,rate,1,ShortFraction),0,1)),rate);
                v.Alarm=Bake(name+" catches fire",Mix(rate,(Whoosh(rate),0,.55f),(Resample(source,rate,1,.45f),.04f,1),(Resample(source,rate,AlarmSecondBleatRatio,1),AlarmSecondBleatAt,1)),rate);
                v.Cheer=Bake(name+" river trill",Mix(rate,(Resample(source,rate,1.10f,.34f),0,.72f),(Resample(source,rate,1.32f,.29f),.19f,.47f)),rate);
                v.Pet=Bake(name+" pet boing",Mix(rate,(Boing(rate),0,.75f),(Resample(source,rate,PetBleatRatio,1),PetBleatAt,.7f)),rate);
            }
            else
            {
                // A call with no readable samples (stereo, streamed): play it as is, plus a synthesized boing for the pet.
                v.Call=v.Short=v.Alarm=v.Cheer=call;v.Pet=Bake(name+" pet boing",Boing(SampleRate),SampleRate);
            }
            if(entry!=null && entry.Alarm)v.Alarm=entry.Alarm;
            if(entry!=null && entry.Pet)v.Pet=entry.Pet;
            return voices[kind]=v;
        }
        AudioSource Voice(string label)
        {
            var go=new GameObject(label);go.transform.SetParent(transform,false);
            var v=go.AddComponent<AudioSource>();v.playOnAwake=false;v.loop=false;
            v.spatialBlend=1;v.rolloffMode=AudioRolloffMode.Linear;v.minDistance=.35f;v.maxDistance=5;v.dopplerLevel=0;
            return v;
        }

        // Plays an animal's pet sound at it (local to this transform). The caller owns the reaction and cooldown.
        public void Pet(Vector3 localPosition,float delay=0)=>Pet(EmberdeepAnimal.Sheep,localPosition,delay);
        public void Pet(EmberdeepAnimal kind,Vector3 localPosition,float delay=0)
        {
            if(!pet || AudioListener.pause)return;
            pet.transform.localPosition=localPosition;pet.Stop();pet.clip=VoicesOf(kind).Pet;
            pet.pitch=1+Jitter(PetPitchJitter);pet.volume=PetVolume;PetsPlayed++;
            if(delay>0)pet.PlayDelayed(delay);else pet.Play();
        }

        void Update()=>Tick();
        // One scheduling step on the domain clock (Animals[0].AnimationTime). Public for tests.
        public void Tick()
        {
            if(run==null || voice==null || run.Animals.Length==0 || burning==null || burning.Length!=run.Animals.Length)return;
            float now=run.Animals[0].AnimationTime,dt=Mathf.Max(0,now-lastClock);lastClock=now;
            if(dt<=0 || AudioListener.pause || AudioListener.volume<=0 || run.Phase==FirePhase.Lost){if(voice.isPlaying)voice.Stop();speaker=-1;return;}
            dt=Mathf.Min(dt,.1f);clock+=dt;
            flockGap=Mathf.Max(0,flockGap-dt);alarmGap=Mathf.Max(0,alarmGap-dt);
            bool anyBurning=false;int due=-1;float mostOverdue=0;
            for(int i=0;i<burning.Length;i++)
            {
                var a=run.Animals[i];
                bool onFire=a.OnFire && a.State!=AnimalState.Rescued && a.State!=AnimalState.Lost;
                if(onFire && !burning[i])
                {
                    burning[i]=true;
                    bool alarmed=flockGap<=0 && alarmGap<=0 && clock-lastAlarm[i]>=AlarmRepeatPerSheep;
                    if(alarmed){AlarmsPlayed++;Say(i,VoicesOf(a.Kind).Alarm,AlarmVolume,AlarmPitch+Jitter(.05f));alarmGap=AlarmFlockGap;flockGap=Mathf.Max(flockGap,ReminderFlockGap);lastAlarm[i]=clock;}
                    nextReminder[i]=FirstReminder+(alarmed?0:Jitter(ReminderJitter)+ReminderJitter);
                }
                else if(!onFire)burning[i]=false;
                if(!burning[i])continue;
                anyBurning=true;nextReminder[i]-=dt;
                if(nextReminder[i]<=mostOverdue){mostOverdue=nextReminder[i];due=i;}
            }
            if(speaker>=0 && speaker<run.Animals.Length && voice.isPlaying)voice.transform.localPosition=Mouth(run.Animals[speaker]);
            bool busy=clock<busyUntil;
            if(due>=0 && flockGap<=0 && !busy)
            {
                var said=VoicesOf(run.Animals[due].Kind);
                RemindersPlayed++;Say(due,random.NextDouble()<.5?said.Call:said.Short,ReminderVolume*(1+Jitter(VolumeJitter)),ReminderPitch+Jitter(PitchJitter));
                nextReminder[due]=ReminderInterval+Jitter(ReminderJitter);flockGap=ReminderFlockGap;
            }
            if(anyBurning){calmNext=Mathf.Max(calmNext,CalmInterval*.5f);return;}
            if(run.Phase==FirePhase.Cleared || run.Phase==FirePhase.Won)
            {
                if(CheersPlayed>=2 || clock<nextCheer || busy || (pet && pet.isPlaying))return;
                for(int i=0;i<run.Animals.Length;i++)
                {
                    var a=run.Animals[i];
                    if(i==firstCheerer || a.HeldBy>=0 || !a.AtRiver)continue;
                    if(CheersPlayed==0)firstCheerer=i;
                    CheersPlayed++;
                    Say(i,VoicesOf(a.Kind).Cheer,.17f,1+Jitter(.035f));
                    nextCheer=clock+5.6f;
                    break;
                }
                return;
            }
            calmNext-=dt;
            if(calmNext>0 || clock<busyUntil)return;
            calmNext=CalmInterval+Jitter(CalmJitter);
            int start=random.Next(run.Animals.Length);
            for(int k=0;k<run.Animals.Length;k++)
            {
                int i=(start+k)%run.Animals.Length;var a=run.Animals[i];
                if(a.State==AnimalState.Lost || a.HeldBy>=0)continue;
                CalmPlayed++;Say(i,VoicesOf(a.Kind).Short,CalmVolume,CalmPitch+Jitter(PitchJitter));break;
            }
        }
        void Say(int sheep,AudioClip clip,float volume,float pitch)
        {
            speaker=sheep;voice.Stop();voice.clip=clip;voice.volume=volume;voice.pitch=pitch;
            busyUntil=clock+(clip?clip.length/Mathf.Max(.1f,pitch):0);
            voice.transform.localPosition=Mouth(run.Animals[sheep]);voice.Play();
        }
        static Vector3 Mouth(FireRun.Animal a)=>a.Position+Vector3.up*FireRun.AnimalHeight;
        float Jitter(float range)=>((float)random.NextDouble()*2-1)*range;
        void OnDisable(){if(voice)voice.Stop();if(pet)pet.Stop();speaker=-1;}
        void OnDestroy(){foreach(var c in baked)if(c){if(Application.isPlaying)Destroy(c);else DestroyImmediate(c);}baked.Clear();}

        // ---- Baking --------------------------------------------------------------------------------
        // Headset check 2026-12-06 (owner: the sheep stood out, "raise their volumes"): the recorded calls came in ~22-28 dB
        // under the sheep bleat (BS.1770 loudness: sheep -12.2 LUFS; hog -36, jackrabbit -39, bear -39, deer -34, raccoon -40)
        // and nothing leveled them. Every other kind's call is now brought to the bleat's loudness (CallLoudness) before
        // baking, so all volumes above, tuned on the sheep, hold for every animal. Peaks past LevelCeiling are rounded off
        // by a soft clip rather than lowering the whole call (the raccoon's chitter needs ~6 dB of that).
        public const float CallLoudness=-12.2f,LevelCeiling=.95f; // LUFS, linear
        // Scales a call in place to CallLoudness; false when it is already within .5 dB.
        public static bool Level(float[] samples,int rate)
        {
            float loudness=Loudness(samples,rate);
            if(!float.IsFinite(loudness) || Mathf.Abs(CallLoudness-loudness)<.5f)return false;
            float gain=Mathf.Pow(10,(CallLoudness-loudness)/20);
            for(int i=0;i<samples.Length;i++)
            {
                float x=samples[i]*gain;
                samples[i]=Mathf.Abs(x)<=LevelCeiling*.8f?x:Mathf.Sign(x)*(LevelCeiling*.8f+LevelCeiling*.2f*Tanh((Mathf.Abs(x)-LevelCeiling*.8f)/(LevelCeiling*.2f)));
            }
            return true;
        }
        static float Tanh(float x){float e=Mathf.Exp(2*x);return (e-1)/(e+1);}
        // BS.1770 integrated loudness (K-weighting, 400 ms blocks every 100 ms, -70 LUFS absolute and -10 LU relative gates);
        // a call shorter than one block is measured whole.
        public static float Loudness(float[] samples,int rate)
        {
            if(samples==null || samples.Length==0)return float.NegativeInfinity;
            double k=System.Math.Tan(System.Math.PI*1681.974450955533/rate),q=.7071752369554196,vh=System.Math.Pow(10,3.999843853973347/20),vb=System.Math.Pow(vh,.4996667741545416),a0=1+k/q+k*k;
            var shelf=Biquad(samples,(vh+vb*k/q+k*k)/a0,2*(k*k-vh)/a0,(vh-vb*k/q+k*k)/a0,2*(k*k-1)/a0,(1-k/q+k*k)/a0);
            k=System.Math.Tan(System.Math.PI*38.13547087602444/rate);q=.5003270373238773;a0=1+k/q+k*k;
            var weighted=Biquad(shelf,1,-2,1,2*(k*k-1)/a0,(1-k/q+k*k)/a0);
            int block=Mathf.Min(weighted.Length,Mathf.RoundToInt(.4f*rate)),hop=Mathf.Max(1,Mathf.RoundToInt(.1f*rate));
            var means=new System.Collections.Generic.List<double>();
            for(int i=0;i+block<=weighted.Length;i+=hop){double s=0;for(int j=0;j<block;j++)s+=weighted[i+j]*weighted[i+j];means.Add(s/block);}
            double absolute=System.Math.Pow(10,(-70+.691)/10),sum=0;int n=0;
            foreach(var m in means)if(m>absolute){sum+=m;n++;}
            if(n==0)return float.NegativeInfinity;
            double relative=sum/n*.1;sum=0;n=0;
            foreach(var m in means)if(m>absolute && m>relative){sum+=m;n++;}
            return (float)(-.691+10*System.Math.Log10(sum/n));
        }
        static double[] Biquad(System.Collections.Generic.IReadOnlyList<float> x,double b0,double b1,double b2,double a1,double a2)
        {
            var y=new double[x.Count];double x1=0,x2=0,y1=0,y2=0;
            for(int i=0;i<y.Length;i++){double v=x[i],o=b0*v+b1*x1+b2*x2-a1*y1-a2*y2;x2=x1;x1=v;y2=y1;y1=o;y[i]=o;}
            return y;
        }
        static double[] Biquad(double[] x,double b0,double b1,double b2,double a1,double a2)
        {
            var y=new double[x.Length];double x1=0,x2=0,y1=0,y2=0;
            for(int i=0;i<y.Length;i++){double v=x[i],o=b0*v+b1*x1+b2*x2-a1*y1-a2*y2;x2=x1;x1=v;y2=y1;y1=o;y[i]=o;}
            return y;
        }
        static float[] Samples(AudioClip clip,out int rate)
        {
            rate=SampleRate;
            if(!clip)return null;
            if(clip.loadState!=AudioDataLoadState.Loaded)clip.LoadAudioData();
            if(clip.loadState!=AudioDataLoadState.Loaded || clip.channels!=1)return null;
            var data=new float[clip.samples];
            if(!clip.GetData(data,0))return null;
            rate=clip.frequency;return data;
        }
        // Linear resample by ratio (>1 = higher and shorter), keeping the first fraction with a 25 ms fade out.
        static float[] Resample(float[] source,int rate,float ratio,float fraction)
        {
            int length=Mathf.Max(1,Mathf.FloorToInt(source.Length*fraction/ratio));
            var result=new float[length];int fade=Mathf.Max(1,Mathf.Min(length/4,Mathf.RoundToInt(.025f*rate)));
            for(int i=0;i<length;i++)
            {
                float at=i*ratio;int a=Mathf.Min(source.Length-1,(int)at),b=Mathf.Min(source.Length-1,a+1);
                result[i]=Mathf.Lerp(source[a],source[b],at-a)*(fraction<1?Mathf.Clamp01((length-1-i)/(float)fade):1);
            }
            return result;
        }
        static float[] Mix(int rate,params (float[] samples,float at,float gain)[] parts)
        {
            int length=0;foreach(var p in parts)length=Mathf.Max(length,Mathf.RoundToInt(p.at*rate)+p.samples.Length);
            var result=new float[length];
            foreach(var p in parts){int start=Mathf.RoundToInt(p.at*rate);for(int i=0;i<p.samples.Length;i++)result[start+i]+=p.samples[i]*p.gain;}
            for(int i=0;i<length;i++)result[i]=Mathf.Clamp(result[i],-.95f,.95f);
            return result;
        }
        AudioClip Bake(string label,float[] samples,int rate)
        {
            var clip=AudioClip.Create(label,samples.Length,1,rate,false);clip.SetData(samples,0);baked.Add(clip);return clip;
        }
        // Low "fwoomp" of catching fire: filtered noise swell over a falling thump.
        static float[] Whoosh(int rate)
        {
            int count=Mathf.RoundToInt(.32f*rate);var s=new float[count];uint seed=90731u;float filtered=0,phase=0;
            for(int i=0;i<count;i++)
            {
                float t=i/(float)rate;seed=seed*1664525u+1013904223u;float noise=((seed>>8)/16777215f)*2-1;
                filtered=Mathf.Lerp(filtered,noise,.09f+.25f*Mathf.Clamp01(t/.12f));
                phase+=2*Mathf.PI*Mathf.Lerp(95,48,t/.32f)/rate;
                float envelope=Mathf.Clamp01(t/.018f)*Mathf.Exp(-t*9);
                s[i]=(filtered*1.6f+Mathf.Sin(phase)*.45f)*envelope;
            }
            return s;
        }
        // Cartoon spring: a rising twang with a decaying wobble.
        static float[] Boing(int rate)
        {
            int count=Mathf.RoundToInt(.42f*rate);var s=new float[count];float phase=0;
            for(int i=0;i<count;i++)
            {
                float t=i/(float)rate;
                float f=230*(1+.95f*(1-Mathf.Exp(-t*9)))*(1+.12f*Mathf.Sin(2*Mathf.PI*15*t)*Mathf.Exp(-t*5));
                phase+=2*Mathf.PI*f/rate;
                float envelope=Mathf.Clamp01(t/.004f)*Mathf.Exp(-t*6.5f)*Mathf.Clamp01((count-1-i)/(.012f*rate));
                s[i]=(Mathf.Sin(phase)*.62f+Mathf.Sin(phase*2)*.14f)*envelope;
            }
            return s;
        }
    }
}
