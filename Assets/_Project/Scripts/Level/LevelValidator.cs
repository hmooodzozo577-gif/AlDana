using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Enforces every B5 map rule and computes the breath estimate of the round trip to Al-Dana.
    /// Runs as an EditMode test and before every build; the QA autopilot reuses its block graph.
    /// </summary>
    public static class LevelValidator
    {
        public sealed class Report
        {
            public bool ok = true;
            public readonly List<string> lines = new List<string>();
            public float oneWay = float.NaN, roundTrip = float.NaN;
            public int shallows, middle, deep;
            public readonly List<Vector2Int> path = new List<Vector2Int>();

            public void Fail(string s) { ok = false; lines.Add("FAIL  " + s); }
            public void Ok(string s) => lines.Add("ok    " + s);
            public override string ToString()
            {
                var sb = new StringBuilder();
                foreach (var l in lines) sb.AppendLine(l);
                sb.AppendLine($"breath estimate (round trip, no vents): {roundTrip:F2} s");
                sb.Append(ok ? "RESULT: PASS" : "RESULT: FAIL");
                return sb.ToString();
            }
        }

        public static Report Validate(LevelData L, float swimSpeed, BreathSettings breath)
        {
            var rep = new Report();
            foreach (var e in L.parseErrors) rep.Fail(e);
            if (!rep.ok) return rep;
            rep.Ok("map is 64 × 40");

            // Rule 1
            var D = L.Find('D');
            if (D.Count != 1) rep.Fail($"rule 1: expected exactly one D, found {D.Count}");
            else if (D[0].y < 35) rep.Fail($"rule 1: D at row {D[0].y} (needs row 35 or deeper)");
            else if (!L.IsSolid(D[0].x, D[0].y + 1)) rep.Fail("rule 1: D does not sit on a solid tile");
            else rep.Ok($"rule 1: D at column {D[0].x}, row {D[0].y}");

            // Rule 2
            var O = L.Find('o');
            foreach (var o in O)
            {
                int z = LevelData.RowZoneIndex(o.y);
                if (z == 0) rep.shallows++; else if (z == 1) rep.middle++; else rep.deep++;
                if (!L.IsSolid(o.x, o.y + 1)) rep.Fail($"rule 2: oyster {o} is not on a solid tile");
                if (L.IsSolid(o.x, o.y - 1)) rep.Fail($"rule 2: oyster {o} has no open tile above");
            }
            if (O.Count < 24 || O.Count > 40) rep.Fail($"rule 2: {O.Count} oysters (needs 24–40)");
            else if (rep.shallows < 10 || rep.middle < 8 || rep.deep < 6) rep.Fail($"rule 2: oysters by zone {rep.shallows}/{rep.middle}/{rep.deep} (needs 10/8/6)");
            else rep.Ok($"rule 2: {O.Count} oysters: shallows {rep.shallows}, middle {rep.middle}, deep {rep.deep}");

            // Rule 3
            var V = L.Find('v');
            int vm = 0, vd = 0;
            foreach (var v in V)
            {
                int z = LevelData.RowZoneIndex(v.y);
                if (z == 1) vm++; else if (z == 2) vd++;
                if (!L.IsSolid(v.x, v.y + 1)) rep.Fail($"rule 3: vent {v} is not on a solid tile");
            }
            if (V.Count != 2 || vm != 1 || vd != 1) rep.Fail($"rule 3: {V.Count} vents (needs one in the Middle and one in the Deep)");
            else rep.Ok("rule 3: one vent in the Middle and one in the Deep");

            // Rule 4
            var g = new BlockGraph(L);
            if (!g.Reached(g.Start)) rep.Fail($"rule 4: the start block {g.Start} is not open");
            var unreached = new List<string>();
            foreach (var o in O) if (!g.TileReachable(o)) unreached.Add("o" + o);
            foreach (var v in V) if (!g.TileReachable(v)) unreached.Add("v" + v);
            foreach (var d in D) if (!g.TileReachable(d)) unreached.Add("D" + d);
            if (unreached.Count > 0) rep.Fail("rule 4: unreachable: " + string.Join(", ", unreached));
            else rep.Ok($"rule 4: every oyster, both vents and the clam are reachable ({g.ReachedCount} blocks)");

            // Rule 5
            int lc = L.LadderColumn;
            bool r5 = true;
            foreach (var j in L.jellyfish)
            {
                float drift = float.IsNaN(j.driftX) ? 0f : j.driftX;
                float near = Mathf.Max(0f, Mathf.Abs(j.tile.x - lc) - drift);
                if (near <= 8f) { rep.Fail($"rule 5: jellyfish {j.tile} comes within {near:F1} tiles of the ladder"); r5 = false; }
                if (j.tile.y < 12 || j.tile.y > 38) { rep.Fail($"rule 5: jellyfish {j.tile} outside rows 12–38"); r5 = false; }
            }
            foreach (var s in L.sharks)
            {
                var pts = new List<Vector2Int> { s.tile };
                pts.AddRange(s.waypoints);
                foreach (var p in pts)
                {
                    if (Mathf.Abs(p.x - lc) <= 8) { rep.Fail($"rule 5: shark point {p} within 8 tiles of the ladder"); r5 = false; }
                    if (p.y < 26 || p.y > 38) { rep.Fail($"rule 5: shark point {p} outside rows 26–38"); r5 = false; }
                }
            }
            if (r5) rep.Ok("rule 5: hazards keep away from the ladder and stay in their rows");

            // Rule 7
            bool r7 = true;
            for (int r = 0; r <= 1; r++)
                for (int c = lc - 6; c <= lc + 6; c++)
                    if (c >= 0 && c < LevelData.Cols && L.At(c, r) != '.') { rep.Fail($"rule 7: tile ({c},{r}) near the ladder is not open water"); r7 = false; }
            if (r7) rep.Ok("rule 7: rows 0–1 within 6 columns of the ladder are open water");

            // Rule 8
            bool r8 = true;
            foreach (var j in L.Find('j'))
                if (!L.jellyfish.Exists(x => x.tile == j)) { rep.Fail($"rule 8: jellyfish tile {j} has no meta entry"); r8 = false; }
            foreach (var j in L.jellyfish)
                if (L.At(j.tile.x, j.tile.y) != 'j') { rep.Fail($"rule 8: meta jellyfish {j.tile} is not a 'j' in the map"); r8 = false; }
            foreach (var s in L.Find('s'))
                if (!L.sharks.Exists(x => x.tile == s)) { rep.Fail($"rule 8: shark tile {s} has no meta entry"); r8 = false; }
            foreach (var s in L.sharks)
            {
                if (L.At(s.tile.x, s.tile.y) != 's') { rep.Fail($"rule 8: meta shark {s.tile} is not an 's' in the map"); r8 = false; }
                foreach (var w in s.waypoints)
                    if (L.IsSolid(w.x, w.y)) { rep.Fail($"rule 8: waypoint {w} is not a water tile"); r8 = false; }
            }
            if (r8) rep.Ok("rule 8: every j and s has a meta entry and every waypoint is water");

            // Rule 6
            if (D.Count == 1 && g.Reached(g.Start))
            {
                float one = g.ShortestPath(g.Start, g.BlocksContaining(D[0]), swimSpeed, row => breath.Multiplier(ZoneOfRow(row)), rep.path);
                rep.oneWay = one;
                rep.roundTrip = 2f * one;
                if (float.IsInfinity(one)) rep.Fail("rule 6: no path to D");
                else if (rep.roundTrip < 30f || rep.roundTrip > 45f) rep.Fail($"rule 6: breath round trip {rep.roundTrip:F2} s (needs 30–45 s)");
                else rep.Ok($"rule 6: breath round trip {rep.roundTrip:F2} s (one way {one:F2} s)");
            }
            return rep;
        }

        public static Zone ZoneOfRow(int row) => row <= 9 ? Zone.Shallows : row <= 24 ? Zone.Middle : Zone.Deep;
    }
}
