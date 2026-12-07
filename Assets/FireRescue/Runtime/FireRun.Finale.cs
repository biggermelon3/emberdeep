using UnityEngine;

namespace FireRescue
{
    // LoopSpec §9 finale: the sheep each level ended with (AnimalsSafe at its clear; a replayed level keeps its best). The
    // camp's night finale gathers that many on the island (EmberdeepFinaleFlow.FlockSize caps it).
    public sealed partial class FireRun
    {
        int[] sheepSaved=System.Array.Empty<int>();
        public int SheepSavedTotal {get{int n=0;foreach(var s in sheepSaved)n+=s;return n;}}
        public int SheepSavedAt(int stage)=>stage>=0 && stage<sheepSaved.Length?sheepSaved[stage]:0;
        void RecordSheepSaved()
        {
            if(Stage<0)return;
            if(sheepSaved.Length<=Stage)System.Array.Resize(ref sheepSaved,Mathf.Max(Stage+1,StageCount));
            sheepSaved[Stage]=Mathf.Max(sheepSaved[Stage],AnimalsSafe);
        }
    }
}
