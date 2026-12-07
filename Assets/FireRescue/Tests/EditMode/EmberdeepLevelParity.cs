using System.Globalization;
using System.Text;
using UnityEngine;

namespace FireRescue.Tests
{
    // LEVELDATA (2026-12-05): every level moved from the code table (EmberdeepLevels.Stages, string maps) to an
    // EmberdeepLevelAsset. This dump is what "plays exactly as before" means: the whole board a level builds (every hex
    // tile with its kind, flags and lift, fords, decor slots, the vane), the sim state at the start (trees, grass, cabins,
    // sheep homes / refuges / pastures, tray pieces, piece corners, clocks, wind, rewards) and the level bot (idle, one
    // plain player, the nine players, the water paths). EmberdeepLevelParity.golden.txt was written by DumpAll on the code
    // levels (cs:427 + wave 1, HEIGHTS2 2.5x) before the table was deleted; EmberdeepLevelDataTests compares the assets'
    // dump with it. Floats round-trip ("R"), so any change shows. The one hand edit since: the two "name" lines of the
    // levels renamed on 2026-12-06 (SHEEP MEADOW -> CLOVER MEADOW, SHEEPFOLD -> FERN SLOPE; ids kept). Cabin facing (tile
    // Yaw, CabinSpotYaws) is looks only and not in the dump.
    public static class EmberdeepLevelParity
    {
        static readonly CultureInfo C=CultureInfo.InvariantCulture;
        static string F(float v)=>v.ToString("R",C);
        static string V(Vector2 v)=>F(v.x)+","+F(v.y);
        static string V(Vector3 v)=>F(v.x)+","+F(v.y)+","+F(v.z);
        // Dumps use LF line ends on every platform (AppendLine writes CRLF on Windows).
        public static string N(string text)=>text.Replace("\r\n","\n");

        // The board and the start of the fight for one stage of the campaign (EmberdeepLevelBot.Load: a fresh run in Plan).
        public static string Board(int stage)
        {
            var run=EmberdeepLevelBot.Load(stage);var level=run.Level;var sb=new StringBuilder();
            sb.Append("name ").Append(run.StageName).AppendLine();
            sb.Append("level columns ").Append(level.Columns).Append(" rows ").Append(level.Rows).Append(" halfrows ").Append(level.HalfRows)
                .Append(" trees ").Append(level.Trees.Length).Append(" grass ").Append(level.Grass.Length).Append(" cabins ").Append(level.Cabins.Length)
                .Append(" homes ").Append(level.SheepHomes.Length).Append(" starts ").Append(level.Starts).AppendLine();
            sb.Append("clocks catch ").Append(F(level.TreeCatch)).Append(" burn ").Append(F(level.TreeBurn)).Append(" heat ").Append(F(level.StartHeat))
                .Append(" limit ").Append(level.BurnLimit).Append(" par ").Append(F(level.Par)).Append(" fan ").Append(level.Fan).AppendLine();
            var w=level.Wind;
            sb.Append("wind ").Append(F(w.Degrees)).Append(' ').Append(F(w.Strength)).Append(' ').Append(F(w.ShiftAt)).Append(' ').Append(F(w.ShiftDegrees)).Append(' ').Append(F(w.ShiftStrength)).AppendLine();
            // " 0 False" and the empty dighint line: where the excavators, the plane and the dig hint were (cut 2026-12-05), so a
            // level that never had them dumps as it did at the export.
            sb.Append("pieces ").Append(level.Pieces.Towers).Append(" 0 False").AppendLine();
            sb.Append("towerhints");foreach(var h in level.TowerHints)sb.Append(' ').Append(h);sb.AppendLine();
            sb.Append("dighint").AppendLine();
            sb.Append("seed ").Append(EmberdeepHexBoard.SeedOf(level)).AppendLine();
            sb.Append("homes");foreach(var h in level.SheepHomes)sb.Append(' ').Append(V(h));sb.AppendLine();
            sb.Append("cabinspots");foreach(var h in level.Cabins)sb.Append(' ').Append(V(h));sb.AppendLine();
            // The run.
            sb.Append("run field ").Append(run.FieldColumns).Append('x').Append(run.FieldRows).Append(" limit ").Append(run.BurnLimit).Append(" par ").Append(F(run.ParTime))
                .Append(" catch ").Append(F(run.CatchSeconds(FireFuel.Tree))).Append(' ').Append(F(run.CatchSeconds(FireFuel.Grass)))
                .Append(" burn ").Append(F(run.BurnPerSecond(FireFuel.Tree))).Append(' ').Append(F(run.BurnPerSecond(FireFuel.Grass)))
                .Append(" sheepcoins ").Append(run.AnimalReward).Append(" palm ").Append(run.IsPalmLesson).Append(" fanunlocked ").Append(run.FanUnlocked).AppendLine();
            var plan=run.WindPlan;var set=run.PieceSet;
            sb.Append("run wind ").Append(F(plan.Degrees)).Append(' ').Append(F(plan.Strength)).Append(' ').Append(F(plan.ShiftAt)).Append(' ').Append(F(plan.ShiftDegrees)).Append(' ').Append(F(plan.ShiftStrength))
                .Append(" set ").Append(set.Towers).Append(" 0 False").AppendLine();
            sb.Append("lanes");foreach(var x in run.FieldLanes())sb.Append(' ').Append(F(x));sb.AppendLine();
            for(int i=0;i<run.Tiles.Length;i++){var t=run.Tiles[i];sb.Append("ftile ").Append(t.Column).Append(' ').Append(t.Row).Append(' ').Append(t.Kind).Append(' ').Append(t.Cell).Append(' ').Append(V(t.Position)).AppendLine();}
            foreach(var t in run.Trees)sb.Append("tree ").Append(V(t.Position)).Append(' ').Append(t.State).Append(' ').Append(F(t.Heat)).Append(' ').Append(F(t.Fuel)).Append(' ').Append(t.Kind).AppendLine();
            foreach(var t in run.Grass)sb.Append("grass ").Append(V(t.Position)).Append(' ').Append(t.State).Append(' ').Append(F(t.Heat)).Append(' ').Append(F(t.Fuel)).Append(' ').Append(t.Kind).AppendLine();
            foreach(var p in run.Props)sb.Append("prop ").Append(p.Kind).Append(' ').Append(V(p.Position)).Append(' ').Append(F(p.Health01)).AppendLine();
            foreach(var a in run.Animals)sb.Append("sheep ").Append(V(a.Home)).Append(' ').Append(V(a.Position)).Append(' ').Append(V(a.Refuge)).Append(' ').Append(V(a.Pasture)).Append(' ').Append(a.State).AppendLine();
            // Tower spots (tile middles since 2026-12-05) where the corners were: a level without towers has none either way.
            foreach(var p in run.Pieces)sb.Append("piece ").Append(p.Kind).Append(' ').Append(p.Spot).AppendLine();
            sb.Append("corners ").Append(run.Spots.Length);foreach(var c in run.Spots)sb.Append(' ').Append(V(c));sb.AppendLine();
            // The whole board.
            var board=run.Board;
            sb.Append("board columns ").Append(board.Columns).Append(" tiles ").Append(board.Tiles.Length).Append(" lift ").Append(F(board.MinLift)).Append("..").Append(F(board.MaxLift))
                .Append(" vane ").Append(V(board.VaneAnchor)).AppendLine();
            foreach(var t in board.Tiles)
                sb.Append("tile ").Append(t.Column).Append(' ').Append(t.Row).Append(' ').Append(t.Kind).Append(' ').Append(t.Field).Append(' ').Append(V(t.Position))
                    .Append(t.Edge?" edge":"").Append(t.OffBoard?" off":"").Append(t.Apron?" apron":"").Append(t.Jut?" jut":"").Append(" lift ").Append(F(t.Lift)).AppendLine();
            foreach(var f in board.Fords)sb.Append("ford ").Append(f.Tile).Append(' ').Append(V(f.A)).Append(' ').Append(V(f.B)).AppendLine();
            sb.Append("decor");foreach(int d in board.DecorSlots)sb.Append(' ').Append(d);sb.AppendLine();
            return N(sb.ToString());
        }
        static string Result(EmberdeepLevelBot.Result r)=>$"{r.Phase} {F(r.Seconds)} burnt {r.Burnt}/{r.Limit} stars {r.Stars} sheep {r.SheepSaved}/{r.SheepTotal} lost {r.SheepLost} cabins {r.CabinsSaved}/{r.CabinsTotal} dry {r.TimesDry} pumped {F(r.Pumped)} towers {r.TowersRained}/{r.TowersLost} rain {F(r.TowerRainSeconds)} catches {r.Catches} misses {r.ForecastMisses} fan {r.FanStarts} {F(r.FanSeconds)}";
        static string Spread(EmberdeepLevelBot.Spread s)=>$"{F(s.Median)} {F(s.Min)} {F(s.Max)} {s.Cleared}/{s.WithinPar}/{s.Runs}";
        // One stage: no player, the plain bot (and the run's coins and stars after it), the nine plain players.
        public static string Bot(int stage)
        {
            var sb=new StringBuilder();
            sb.Append("idle ").Append(Result(EmberdeepLevelBot.Idle(stage))).AppendLine();
            var run=EmberdeepLevelBot.Load(stage);var r=new EmberdeepLevelBot().Play(run,run.Level);
            sb.Append("bot ").Append(Result(r)).Append(" coins ").Append(run.Coins).Append(" score ").Append(run.Score).AppendLine();
            sb.Append("nine ").Append(Spread(EmberdeepLevelBot.PlayPathSpread(stage,EmberdeepLevelBot.UpgradePath.None,0))).AppendLine();
            return N(sb.ToString());
        }
        // The water-path table (LoopSpec §8 / §7): campaign coins before each level, the path level, five nine-player spreads.
        public static string Paths()
        {
            var sb=new StringBuilder();
            foreach(var row in EmberdeepLevelBot.PathRows())
                sb.Append("path ").Append(row.Stage).Append(" coins ").Append(row.Coins).Append(" level ").Append(row.Level).Append(" par ").Append(F(row.Par))
                    .Append(" | ").Append(Spread(row.Plain)).Append(" | ").Append(Spread(row.Pump)).Append(" | ").Append(Spread(row.Refill))
                    .Append(" | ").Append(Spread(row.PumpMax)).Append(" | ").Append(Spread(row.RefillMax)).AppendLine();
            return N(sb.ToString());
        }
        public const string GoldenPath="Assets/FireRescue/Tests/EditMode/EmberdeepLevelParity.golden.txt";
        // "<export stage> <id> <fingerprint hash>" per level, written right after the export (WriteFingerprints): a level whose
        // asset no longer hashes the same was edited on purpose since, and its parity check stands down.
        public const string FingerprintPath="Assets/FireRescue/Tests/EditMode/EmberdeepLevelParity.fingerprints.txt";
        public static string Hash(string text)
        {
            ulong h=14695981039346656037UL;
            foreach(char c in text){h^=c;h*=1099511628211UL;}
            return h.ToString("x16");
        }
        public static void WriteFingerprints(EmberdeepLevelOrder order)
        {
            var sb=new StringBuilder();
            for(int i=0;i<order.Levels.Count;i++)sb.Append(i).Append(' ').Append(order.Levels[i].Id).Append(' ').Append(Hash(order.Levels[i].Fingerprint())).Append('\n');
            System.IO.File.WriteAllText(FingerprintPath,sb.ToString());
        }
        // Sections "== board <stage>", "== bot <stage>", "== paths".
        public static string DumpAll(int stages)
        {
            var sb=new StringBuilder();
            for(int s=0;s<stages;s++){sb.Append("== board ").Append(s).AppendLine();sb.Append(Board(s));}
            for(int s=0;s<stages;s++){sb.Append("== bot ").Append(s).AppendLine();sb.Append(Bot(s));}
            sb.Append("== paths").AppendLine();sb.Append(Paths());
            return N(sb.ToString());
        }
        // The text of one section of a dump ("board 3", "bot 3", "paths"), or null.
        public static string Section(string dump,string name)
        {
            string head="== "+name+"\n";int at=dump.IndexOf(head,System.StringComparison.Ordinal);if(at<0)return null;
            at+=head.Length;int end=dump.IndexOf("\n== ",at-1,System.StringComparison.Ordinal);
            return end<0?dump.Substring(at):dump.Substring(at,end+1-at);
        }
    }
}
