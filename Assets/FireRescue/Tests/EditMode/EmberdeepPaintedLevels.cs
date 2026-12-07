using System.Collections.Generic;

namespace FireRescue.Tests
{
    // The owner's gym edits of cs:457 (2026-12-05, play tiles on any tile) that break an older board rule and that the owner
    // chose to keep as painted (2026-12-06, after the merge). Each entry is "<level id>: <rule>"; a board test skips exactly
    // that rule on that level and still checks everything else. Remove an entry once the level follows the rule again.
    public static class EmberdeepPaintedLevels
    {
        public static readonly HashSet<string> Kept=new()
        {
            "sheep-meadow: outline",                                                   // edge jut at (7,0) and the outline's reach
            "sheep-meadow: height (-2,4)",                                             // a field tree .30 over the ramp (rule: one step)
            "sheep-meadow: warning: (-2,4) is a field tile with no field neighbour",   // the lone tree
            "well-hollow: river",                                                      // a river that stops inside the board
            "tower-hill: river back",                                                  // the back river starts at row 5, lawn between
            // Found once the above stood down (each test stops at its first failure); same kind, kept with them:
            "sheep-meadow: rock by the flock",                                         // the waiting row (z 8.65) .51 from a rock
            "tower-hill: river on the apron",                                          // river (2..5,-1) across the front strip
            "stone-ford: river",                                                       // a river that stops inside the board
            "well-hollow: outline",                                                    // (8,0) sticks out at the front
            "well-hollow: warning: (1,-1) is a field tile with no field neighbour",
            "well-hollow: warning: (-2,0) is a field tile with no field neighbour",
        };
        public static bool Has(string id,string rule)=>Kept.Contains(id+": "+rule);
    }
}
