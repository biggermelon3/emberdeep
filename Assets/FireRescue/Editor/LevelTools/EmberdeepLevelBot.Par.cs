using System.Globalization;
using UnityEngine;

namespace FireRescue
{
    // Measure par (LoopSpec §8, the LV2 rule; the gym's button): the three-star time a level should have, from the bot.
    //   par = the largest of  ceil5(1.5 x the nine plain players' median)          (EmberdeepLevelBot.PlayPathSpread)
    //                         ceil5(1.15 x the pump-only path's median)            at the path level the campaign's coins
    //                         ceil5(1.15 x the refill-only path's median)          before this stage buy (refill: from
    //                                                                              level 1 on, as the path gate)
    //                         ceil5(the slowest plain player)                      (every one of the nine within par)
    // On the code levels this gives their pars (EmberdeepLevelDataTests.MeasureParGivesEveryUneditedLevelItsPar); SHEEP
    // MEADOW keeps 35 by it.
    public sealed partial class EmberdeepLevelBot
    {
        public sealed class ParMeasure
        {
            public int Stage,PathLevel;public float Par;public Spread Plain,Pump,Refill;
            public override string ToString()
            {
                var c=CultureInfo.InvariantCulture;
                return $"par {Par.ToString("0",c)}: plain {Plain}, pump L{PathLevel} {Pump}, refill L{PathLevel} {Refill}";
            }
        }
        public static float Ceil5(float seconds)=>float.IsPositiveInfinity(seconds)?float.PositiveInfinity:Mathf.Ceil(seconds/5-1e-4f)*5;
        // map: the level to measure at that stage (an asset's ToLevel(), a candidate), else the campaign's. coins: the
        // campaign's coins before each stage (CampaignCoins(); pass it when measuring several levels).
        public static ParMeasure MeasurePar(int stage,EmberdeepLevel map=null,int[] coins=null)
        {
            coins??=CampaignCoins();
            int level=LevelsFor(coins[Mathf.Clamp(stage,0,coins.Length-1)]);
            var m=new ParMeasure{Stage=stage,PathLevel=level,
                Plain=PlayPathSpread(stage,UpgradePath.None,0,map),
                Pump=PlayPathSpread(stage,UpgradePath.PumpOnly,level,map),
                Refill=PlayPathSpread(stage,UpgradePath.RefillOnly,level,map)};
            float par=Mathf.Max(Ceil5(1.5f*m.Plain.Median),Ceil5(1.15f*m.Pump.Median),Ceil5(m.Plain.Max));
            if(level>0)par=Mathf.Max(par,Ceil5(1.15f*m.Refill.Median));
            m.Par=par;return m;
        }
    }
}
