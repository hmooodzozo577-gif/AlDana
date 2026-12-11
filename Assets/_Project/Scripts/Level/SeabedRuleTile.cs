using UnityEngine;
using UnityEngine.Tilemaps;

namespace AlDana
{
    /// <summary>
    /// A RuleTile for the seabed (B6): any seabed tile, sand or rock, counts as "This", so the sand and rock skins
    /// join without an edge where the Middle meets the Deep. Its 16 rules follow the 4-bit neighbour mask N=1, E=2, S=4, W=8.
    /// </summary>
    public class SeabedRuleTile : RuleTile
    {
        public override bool RuleMatch(int neighbor, TileBase other)
        {
            bool seabed = other is SeabedRuleTile;
            if (neighbor == 1) return seabed;   // This
            if (neighbor == 2) return !seabed;  // NotThis
            return base.RuleMatch(neighbor, other);
        }
    }
}
