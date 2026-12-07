using System;
using UnityEngine;

namespace FireRescue
{
    // The rescued animals (owner 2026-12-05). The camp (HOW TO PLAY and the camp's two grazers) keeps sheep; every level
    // mixes all six (EmberdeepAnimalMix); the credits give each name its own animal (EmberdeepCamp.Credits). The game's
    // own words still say "sheep" for the flock.
    public enum EmberdeepAnimal { Sheep, Hog, Jackrabbit, Bear, Deer, Raccoon }

    // Resources/EmberdeepAnimals: one entry per EmberdeepAnimal, in enum order (EmberdeepAnimalKitBuilder makes it from
    // Art/Animals and keeps the sound slots on a rebuild).
    public sealed class EmberdeepAnimalKit : ScriptableObject
    {
        public const string ResourcePath="EmberdeepAnimals";
        [Serializable]
        public sealed class Kind
        {
            public EmberdeepAnimal Animal;
            public GameObject Model;
            public Material Material;
            [Tooltip("The 18 Quirky Series clips (Idle_A, Walk, Jump, Spin, ...), found by name.")]
            public AnimationClip[] Clips=Array.Empty<AnimationClip>();
            [Tooltip("Size against the others (1). Every animal is first brought to the old sheep's size (height x length).")]
            public float Size=1;
            [Header("Sounds: empty slots use a synthesized placeholder call (EmberdeepAnimalVoices)")]
            [Tooltip("The animal's own call (bleat, grunt, squeak...). Its calm calls, burning reminders, river cheer and pet sound are baked from this, as the sheep's are from its bleat. Put the file under Art/Animals so it imports mono and decompressed.")]
            public AudioClip Voice;
            [Tooltip("Optional. Catching fire, played as is. Empty: a fire whoosh plus the Voice, twice.")]
            public AudioClip Alarm;
            [Tooltip("Optional. The pet reaction, played as is. Empty: the boing plus the Voice, raised.")]
            public AudioClip Pet;
            public AnimationClip Clip(string name)
            {
                if(Clips!=null)foreach(var c in Clips)if(c && c.name==name)return c;
                return null;
            }
        }
        public Kind[] Kinds=Array.Empty<Kind>();
        public Kind Of(EmberdeepAnimal animal)
        {
            if(Kinds!=null)foreach(var k in Kinds)if(k!=null && k.Animal==animal && k.Model)return k;
            if(Kinds!=null)foreach(var k in Kinds)if(k!=null && k.Animal==EmberdeepAnimal.Sheep && k.Model)return k;
            return null;
        }
        static EmberdeepAnimalKit cached;
        public static EmberdeepAnimalKit Load()=>cached?cached:cached=Resources.Load<EmberdeepAnimalKit>(ResourcePath);
    }

    // Which animal stands where on a level: each level deals all six in its own order (a stable shuffle of its name), so a
    // flock of up to six never repeats one and the same level always shows the same animals. Past six it deals again, in
    // a fresh order that does not start with the animal it just dealt.
    public static class EmberdeepAnimalMix
    {
        public const int Count=6;
        public static EmberdeepAnimal At(string seed,int index)
        {
            if(index<0)index=0;
            int round=index/Count;var order=Order(seed,round);
            if(round>0 && order[0]==Order(seed,round-1)[Count-1]){var t=order[0];order[0]=order[Count-1];order[Count-1]=t;}
            return order[index%Count];
        }
        public static EmberdeepAnimal[] Order(string seed,int round=0)
        {
            var order=new EmberdeepAnimal[Count];for(int i=0;i<Count;i++)order[i]=(EmberdeepAnimal)i;
            uint state=Hash((seed??"")+"#"+round)|1;
            for(int i=Count-1;i>0;i--)
            {
                state^=state<<13;state^=state>>17;state^=state<<5;
                int j=(int)(state%(uint)(i+1));var t=order[i];order[i]=order[j];order[j]=t;
            }
            return order;
        }
        // FNV-1a: string.GetHashCode is not stable across runtimes.
        public static uint Hash(string s){uint h=2166136261;foreach(char c in s){h^=c;h*=16777619;}return h;}
    }

    // How the clips play. The Quirky Series clips are 10 frames at 24 fps (.42 s); Speed slows each to a calmer cycle.
    // Pet reactions (owner 2026-12-05: "random choose jump, spin, etc."): one of Reactions, never the same one twice
    // running on an animal, for Cycles plays of the clip.
    public static class EmberdeepAnimalMotion
    {
        public enum Move { IdleA, IdleB, IdleC, Walk, Run, Eat, Fear, Death, Swim, Bounce, Jump, Spin, Roll, Clicked, Hit, Sit, Fly }
        public static readonly string[] ClipNames={"Idle_A","Idle_B","Idle_C","Walk","Run","Eat","Fear","Death","Swim","Bounce","Jump","Spin","Roll","Clicked","Hit","Sit","Fly"};
        // Playback speed per Move (1 = the clip's own .42 s).
        public static readonly float[] Speed={.38f,.42f,.42f,.75f,1.1f,.45f,.8f,.5f,.8f,.75f,.55f,.5f,.5f,.6f,.7f,.4f,.6f};
        public static readonly Move[] Reactions={Move.Jump,Move.Spin,Move.Bounce,Move.Roll,Move.Clicked};
        public static int Cycles(Move m)=>m==Move.Bounce?2:1;
        public const float ClipLength=10/24f,FadeSeconds=.15f,ReactionFadeIn=.06f,ReactionFadeOut=.14f;
        public static bool Loops(Move m)=>m!=Move.Death;
        public static float Seconds(Move m)=>ClipLength/Speed[(int)m];
        public static float ReactionSeconds(Move m)=>Seconds(m)*Cycles(m);
        // The pet reaction for an animal's n-th pet: a stable pick from Reactions that differs from the previous one.
        public static Move Reaction(int animal,int pet,Move? previous)
        {
            uint h=EmberdeepAnimalMix.Hash("pet"+animal+"/"+pet);
            var m=Reactions[(int)(h%(uint)Reactions.Length)];
            if(previous.HasValue && m==previous.Value)m=Reactions[((int)(h%(uint)Reactions.Length)+1+(int)(h/7%(uint)(Reactions.Length-1)))%Reactions.Length];
            return m;
        }
    }
}
