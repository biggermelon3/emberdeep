using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // LoopSpec §7 REFILL upgrade (owner 2026-12-03): the gem's passive refill, 2.5 -> 5 / 7 / 9 per second and its wait
    // 1.5 -> 1.25 / 1.1 / 1 s, at the pump's prices 60 / 140 / 260. Fireground only; a new expedition resets it (and the pump).
    public sealed class EmberdeepRefillUpgradeTests
    {
        static void SetCoins(FireRun run,int coins)=>typeof(FireRun).GetProperty("Coins").SetValue(run,coins);
        [Test] public void ThreeLevelsRaiseTheRateShortenTheWaitAndCostThePumpsPrices()
        {
            float[] rates={2.5f,5,7,9},waits={1.5f,1.25f,1.1f,1};int[] prices={60,140,260,0};
            Assert.AreEqual(EmberdeepWaterTuning.PassivePerSecond,FireRun.RefillRateAt(0));Assert.AreEqual(EmberdeepWaterTuning.PassiveDelaySeconds,FireRun.RefillDelayAt(0));
            var run=EmberdeepLevelBot.Load(1);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            for(int level=0;level<=FireRun.RefillLevels;level++)
            {
                Assert.AreEqual(level,run.RefillLevel);Assert.AreEqual(rates[level],run.PassiveRate,1e-5f);Assert.AreEqual(waits[level],run.PassiveDelay,1e-5f);
                Assert.AreEqual(prices[level],run.RefillUpgradeCost);
                Assert.AreEqual(run.MagicCapacity/rates[level],run.MagicFillSeconds,1e-3f,"The full-refill time follows");
                SetCoins(run,prices[level]>0?prices[level]-1:9999);Assert.False(run.CanUpgradeRefill,"Short by one coin, or maxed");
                if(prices[level]==0)break;
                SetCoins(run,prices[level]);Assert.True(run.BuyRefillUpgrade());Assert.Zero(run.Coins);
            }
            Assert.False(run.BuyRefillUpgrade(),"Maxed");
            EmberdeepLevelBot.StartFight(run);SetCoins(run,999);Assert.False(run.CanUpgradeRefill,"Not mid-fight");
            Assert.False(new FireRun().CanUpgradeRefill,"Legacy tool flow");
        }
        [Test] public void AMaxedRefillWaitsOneSecondThenFillsAtNine()
        {
            var run=EmberdeepLevelBot.Load(1);SetCoins(run,460);
            for(int i=0;i<3;i++)Assert.True(run.BuyRefillUpgrade());
            EmberdeepLevelBot.StartFight(run);
            while(!run.GemEmpty)run.TickMagic(.1f,true,true);
            for(int i=0;i<10;i++)run.TickMagic(.1f,false,true);
            Assert.Zero(run.MagicWater,"Nothing during the 1 s wait");Assert.True(run.GemPassiveRefilling);
            run.TickMagic(.1f,false,true);Assert.AreEqual(.9f,run.MagicWater,1e-3f,"9 per second");
            for(int i=0;i<10;i++)run.TickMagic(.1f,false,true);Assert.AreEqual(9.9f,run.MagicWater,1e-3f);
        }
        [Test] public void ANewExpeditionResetsBothWaterPathsAndAReplayKeepsThem()
        {
            var run=EmberdeepLevelBot.Load(1);SetCoins(run,1000);
            Assert.True(run.BuyRefillUpgrade());Assert.True(run.BuyPumpUpgrade());
            EmberdeepLevelBot.StartFight(run);Assert.True(run.RetryStage(true));
            Assert.AreEqual(1,run.RefillLevel,"A replay keeps upgrades");Assert.AreEqual(1,run.PumpLevel);
            run.Restart();
            Assert.Zero(run.RefillLevel,"New expedition");Assert.Zero(run.PumpLevel,"Restart now resets the pump too (it did not before 2026-12-03)");
            Assert.AreEqual(EmberdeepWaterTuning.PassivePerSecond,run.PassiveRate);
        }
    }
}
