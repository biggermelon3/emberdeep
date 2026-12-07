using System.Text;

namespace FireRescue
{
    // Level tuning (LEVELS 2026-12-03): one summary of a stage, or of a candidate map at that stage (FireRun.LevelOverride),
    // for the editor console or execute_code while authoring: no player, the plain bot, the bot without the level's fan /
    // pieces / pump, and the two water paths (EmberdeepLevelBot.Upgrades.cs) at an upgrade level.
    public sealed partial class EmberdeepLevelBot
    {
        public static Result Play(int stage,EmberdeepLevel map,EmberdeepLevelBot bot=null)
        {
            bot??=new EmberdeepLevelBot();
            return bot.Play(Load(stage,map),map??EmberdeepLevels.For(stage));
        }
        public static Result Idle(int stage,EmberdeepLevel map,float max=300)=>Play(stage,map,new EmberdeepLevelBot{Act=false,UsePieces=false,MaxSeconds=max});
        // pathLevel < 0: skip the path runs (they play 9 players each, the slow part).
        public static string Tune(int stage,EmberdeepLevel map=null,int pathLevel=-1)
        {
            var level=map??EmberdeepLevels.For(stage);var sb=new StringBuilder();
            sb.Append("par ").Append(level.Par).Append(" catch ").Append(level.TreeCatch).Append(" burn ").Append(level.TreeBurn)
                .Append(" limit ").Append(level.BurnLimit).Append(" trees ").Append(level.Trees.Length).Append(" grass ").Append(level.Grass.Length)
                .Append(" starts ").Append(level.Starts).Append(" sheep ").Append(level.SheepHomes.Length).AppendLine();
            sb.Append("idle    ").Append(Idle(stage,map)).AppendLine();
            sb.Append("bot     ").Append(Play(stage,map)).AppendLine();
            if(level.Fan)sb.Append("nofan   ").Append(Play(stage,map,new EmberdeepLevelBot{UseFan=false})).AppendLine();
            if(level.Pieces.Towers>0)sb.Append("nopiece ").Append(Play(stage,map,new EmberdeepLevelBot{UsePieces=false})).AppendLine();
            sb.Append("nopump  ").Append(Play(stage,map,new EmberdeepLevelBot{Pump=false})).AppendLine();
            if(pathLevel>=0)
            {
                sb.Append("pump-only   L").Append(pathLevel).Append(' ').Append(PlayPathSpread(stage,UpgradePath.PumpOnly,pathLevel,map)).AppendLine();
                sb.Append("refill-only L").Append(pathLevel).Append(' ').Append(PlayPathSpread(stage,UpgradePath.RefillOnly,pathLevel,map)).AppendLine();
            }
            return sb.ToString();
        }
    }
}
