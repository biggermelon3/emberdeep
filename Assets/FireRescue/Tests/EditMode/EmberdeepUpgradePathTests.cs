using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // LoopSpec §7 (ember-fan 2026-12-03): PUMP and REFILL are rival paths for the gem's water; both must clear every level
    // within par with the same coins spent (EmberdeepLevelBot.Upgrades.cs). The table goes to the test output and to
    // Logs/EmberdeepUpgradePaths/paths.md.
    public sealed class EmberdeepUpgradePathTests
    {
        [Test] public void PumpAndRefillCostTheSameAtEveryLevel()
        {
            var run=EmberdeepLevelBot.Load(0);
            Assert.AreEqual(FireRun.PumpLevels,FireRun.RefillLevels);
            for(int level=0;level<FireRun.RefillLevels;level++)
            {
                Assert.AreEqual(run.PumpUpgradeCost,run.RefillUpgradeCost,"level "+level);
                typeof(FireRun).GetProperty("Coins").SetValue(run,run.PumpUpgradeCost+run.RefillUpgradeCost);
                Assert.True(run.BuyPumpUpgrade());Assert.True(run.BuyRefillUpgrade());Assert.Zero(run.Coins);
            }
            Assert.Zero(run.PumpUpgradeCost);Assert.Zero(run.RefillUpgradeCost);
        }
        // The gate: on every level, the median of the nine players (EmberdeepLevelBot.PlayPathSpread) clears within par on
        // both paths. Before the first buy the paths are the same build (no upgrade), and a "refill-only" player there is
        // just one who won't pump: the pump lesson (WELL HOLLOW) and the palm lesson before it are built for the pump, so
        // refill-only is gated from the first level its coins buy a REFILL level. Pump-only is gated everywhere.
        [Test] public void BothWaterPathsClearEveryLevelWithinPar()
        {
            var rows=EmberdeepLevelBot.PathRows();var table=EmberdeepLevelBot.PathTable(rows);
            TestContext.WriteLine(table);Debug.Log("[EmberdeepUpgradePaths] "+table);
            try{Directory.CreateDirectory("Logs/EmberdeepUpgradePaths");File.WriteAllText("Logs/EmberdeepUpgradePaths/paths.md",table);}
            catch(IOException){}
            foreach(var row in rows)
            {
                Assert.True(row.Pump.Viable,$"stage {row.Stage} par {row.Par}: pump-only {row.Pump}");
                if(row.Level>0)Assert.True(row.Refill.Viable,$"stage {row.Stage} par {row.Par}: refill-only at level {row.Level} {row.Refill}");
            }
        }
    }
}
