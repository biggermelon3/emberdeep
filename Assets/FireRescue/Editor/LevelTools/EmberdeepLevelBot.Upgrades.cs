using System.Globalization;
using System.Text;

namespace FireRescue
{
    // LoopSpec §7 balance gate (ember-fan 2026-12-03): the gem's two refill paths, PUMP and REFILL, must both be viable.
    //   PumpOnly:   hammers the pump when the gem runs dry (Pump=true, as the plain bot) and buys only PUMP.
    //   RefillOnly: never pumps (stops and lets the passive refill fill the gem to RefillTo, Pump=false), buys only REFILL.
    // Both buy in the same order at the same coin spend: before level s each path owns as many of its levels as the coins of
    // a plain (no-upgrade) campaign through level s-1 pay for, in price order (PUMP and REFILL cost the same, 60/140/260).
    // Each level is then played fresh, like Play(stage), with those upgrades bought.
    // "Viable" = both clear every level within par (EmberdeepUpgradePathTests).
    public sealed partial class EmberdeepLevelBot
    {
        public enum UpgradePath { None, PumpOnly, RefillOnly }

        // Coins a plain campaign holds before each stage (the plain bot's earnings on every earlier stage, summed).
        public static int[] CampaignCoins()
        {
            var coins=new int[EmberdeepLevels.Count+1];
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var run=Load(stage);new EmberdeepLevelBot().Play(run,EmberdeepLevels.For(stage));
                coins[stage+1]=coins[stage]+run.Coins;
            }
            return coins;
        }
        // How many levels of a 60/140/260 path the coins buy, cheapest first.
        public static int LevelsFor(int coins)
        {
            int level=0,spent=0;
            while(level<FireRun.RefillLevels && spent+EmberdeepWaterTuning.RefillPrices[level]<=coins)spent+=EmberdeepWaterTuning.RefillPrices[level++];
            return level;
        }
        // One stage with the path's upgrade bought up to level (coins granted for exactly those buys). player: the bot to play
        // it with (its Pump flag is set by the path), or a plain one.
        public static Result PlayPath(int stage,UpgradePath path,int level,out FireRun run,EmberdeepLevelBot player=null,EmberdeepLevel map=null)
        {
            run=Load(stage,map);
            for(int i=0;i<level && path!=UpgradePath.None;i++)
            {
                int price=path==UpgradePath.PumpOnly?run.PumpUpgradeCost:run.RefillUpgradeCost;
                typeof(FireRun).GetProperty("Coins").SetValue(run,run.Coins+price);
                bool bought=path==UpgradePath.PumpOnly?run.BuyPumpUpgrade():run.BuyRefillUpgrade();
                if(!bought)throw new System.InvalidOperationException($"stage {stage}: {path} level {i+1} not bought");
            }
            player??=new EmberdeepLevelBot();player.Pump=path!=UpgradePath.RefillOnly;
            return player.Play(run,map??EmberdeepLevels.For(stage));
        }
        public static Result PlayPath(int stage,UpgradePath path,int level)=>PlayPath(stage,path,level,out _);

        // The levels are knife-edged for one scripted player (a tree charring a frame later moves a clear by seconds), so a
        // path is judged on nine: when they refill (RefillTo: pump to / wait for .7, .85, 1 of the gem) x how fast they
        // re-aim (AimSeconds .4, .5, .6). Median time, a loss counting as never.
        public static readonly float[] EnsembleRefillTo={.7f,.85f,1},EnsembleAim={.4f,.5f,.6f};
        public sealed class Spread
        {
            public float Median,Min,Max;public int Cleared,WithinPar,Runs;
            public bool Viable=>Median<=Par;public float Par;
            public override string ToString()
            {
                var c=CultureInfo.InvariantCulture;
                string M(float v)=>float.IsPositiveInfinity(v)?"lost":v.ToString("0.0",c);
                return $"{M(Median)} ({M(Min)}-{M(Max)}, {WithinPar}/{Runs})";
            }
        }
        // map: a candidate map for that stage (tuning), else the table's.
        public static Spread PlayPathSpread(int stage,UpgradePath path,int level,EmberdeepLevel map=null)
        {
            float par=(map??EmberdeepLevels.For(stage)).Par;var times=new System.Collections.Generic.List<float>();var spread=new Spread{Par=par};
            foreach(float to in EnsembleRefillTo)foreach(float aim in EnsembleAim)
            {
                var r=PlayPath(stage,path,level,out _,new EmberdeepLevelBot{RefillTo=to,AimSeconds=aim},map);
                bool ok=r.Cleared && r.SheepLost==0;spread.Runs++;
                if(ok)spread.Cleared++;if(ok && r.Seconds<=par)spread.WithinPar++;
                times.Add(ok?r.Seconds:float.PositiveInfinity);
            }
            times.Sort();spread.Median=times[times.Count/2];spread.Min=times[0];spread.Max=times[times.Count-1];
            return spread;
        }

        public sealed class PathRow
        {
            public int Stage,Coins,Level;public float Par;public Spread Plain,Pump,Refill,PumpMax,RefillMax;
            public bool Viable=>Pump.Viable && Refill.Viable;
        }
        public static PathRow[] PathRows()
        {
            var coins=CampaignCoins();var rows=new PathRow[EmberdeepLevels.Count];
            for(int stage=0;stage<rows.Length;stage++)
            {
                int level=LevelsFor(coins[stage]);
                rows[stage]=new PathRow{Stage=stage,Coins=coins[stage],Level=level,Par=EmberdeepLevels.For(stage).Par,
                    Plain=PlayPathSpread(stage,UpgradePath.None,0),
                    Pump=PlayPathSpread(stage,UpgradePath.PumpOnly,level),Refill=PlayPathSpread(stage,UpgradePath.RefillOnly,level),
                    PumpMax=PlayPathSpread(stage,UpgradePath.PumpOnly,FireRun.PumpLevels),RefillMax=PlayPathSpread(stage,UpgradePath.RefillOnly,FireRun.RefillLevels)};
            }
            return rows;
        }
        // Markdown table: per level, par, coins before it, the path level both own, and each path's median time over the nine
        // players (min-max, how many of the nine clear within par).
        public static string PathTable(PathRow[] rows)
        {
            var c=CultureInfo.InvariantCulture;var sb=new StringBuilder();
            sb.AppendLine("| stage | name | par | coins before | level | plain (pump, lvl 0) | pump-only | refill-only | pump lvl 3 | refill lvl 3 | viable |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach(var row in rows)
                sb.AppendLine($"| {row.Stage} | {FireRun.StageNameFor(true,row.Stage)} | {row.Par.ToString("0",c)} | {row.Coins} | {row.Level} | {row.Plain} | {row.Pump} | {row.Refill} | {row.PumpMax} | {row.RefillMax} | {(row.Viable?"yes":"**NO**")} |");
            return sb.ToString();
        }
    }
}
