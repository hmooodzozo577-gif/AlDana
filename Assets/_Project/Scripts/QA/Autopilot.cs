using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The QA autopilot (7.3, 9): steers the diver along the level validator's 2×2 block paths through the same
    /// IDiverInput a player uses. It plans trips against the breath it has left, dodges hazards with path costs and
    /// the Kick, and leaves every rule to the game (it never teleports or edits the run).
    /// </summary>
    public sealed class Autopilot
    {
        readonly GameModeController gm;
        public readonly LevelData Level;
        public readonly BlockGraph Graph;
        public readonly ScriptedDiverInput Input = new ScriptedDiverInput();
        readonly HashSet<Vector2Int> hazardBlocks = new HashSet<Vector2Int>();

        public float Margin = 3f;
        public string LastAbort { get; private set; }

        public Autopilot(GameModeController controller)
        {
            gm = controller;
            Level = LevelData.Parse(gm.levelMap.text, gm.levelMeta.text);
            Graph = new BlockGraph(Level);
            gm.Diver.Input = Input;
            MarkHazards();
        }

        public void Release() => gm.Diver.Input = new PlayerDiverInput();

        DiverController Diver => gm.Diver;
        Vector2 Pos => Diver.transform.position;
        BalanceData B => gm.Run.B;

        void MarkHazards()
        {
            var jspec = Bootstrap.Db.jellyfish.spec;
            foreach (var j in Level.jellyfish)
            {
                float drift = float.IsNaN(j.driftX) ? jspec.driftRange : j.driftX;
                Vector2 c = LevelData.TileCenter(j.tile.x, j.tile.y);
                float rx = drift + 1.6f, ry = jspec.bobAmplitude + 1.8f;
                for (int bx = 0; bx < LevelData.Cols - 1; bx++)
                    for (int by = 0; by < LevelData.Rows - 1; by++)
                    {
                        Vector2 p = BlockGraph.BlockCenter(new Vector2Int(bx, by));
                        if (Mathf.Abs(p.x - c.x) <= rx && Mathf.Abs(p.y - c.y) <= ry) hazardBlocks.Add(new Vector2Int(bx, by));
                    }
            }
        }

        float ZoneMult(int row) => B.breath.Multiplier(LevelValidator.ZoneOfRow(row));
        float HazardCost(Vector2Int b) => (hazardBlocks.Contains(b) ? 1.5f : 0f) + (InSharkZone(BlockGraph.BlockCenter(b)) ? 0.5f : 0f);

        float Notice => Bootstrap.Db.shark != null ? Bootstrap.Db.shark.spec.noticeRadius : 5f;

        /// <summary>Distance from a point to a shark's patrol route (the polyline through its waypoints).</summary>
        static float RouteDistance(Shark s, Vector2 p)
        {
            var w = s.waypoints;
            if (w == null || w.Count == 0) return Vector2.Distance(s.transform.position, p);
            float best = float.MaxValue;
            for (int i = 0; i < w.Count; i++)
            {
                Vector2 a = w[i], b = w[(i + 1) % w.Count];
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        /// <summary>True where a patrolling shark could notice the diver.</summary>
        public bool InSharkZone(Vector2 p)
        {
            foreach (var s in gm.sharks)
                if (s != null && RouteDistance(s, p) < Notice + 1.0f) return true;
            return false;
        }

        /// <summary>True when it is safe to swim into the shark zone at p now: every shark is patrolling or returning,
        /// and far enough from p that it cannot notice the diver before the diver is through.</summary>
        /// <summary>Forecast: follows the path at swim speed while every shark keeps patrolling, and returns true when
        /// no shark comes within its notice radius (plus a margin) before the diver is out of the shark zone.</summary>
        bool CrossingSafe(List<Vector2Int> path, int from, Vector2? finalPoint)
        {
            var pts = new List<Vector2> { Pos };
            for (int k = from; k < path.Count; k++) pts.Add(BlockGraph.BlockCenter(path[k]));
            if (finalPoint.HasValue) pts.Add(finalPoint.Value);
            float speed = gm.Run.SwimSpeed * 0.85f, dt = 0.05f, margin = 1.0f;
            foreach (var s in gm.sharks)
            {
                if (s == null) continue;
                if (s.State != SharkState.Patrol) return false;
                if (s.waypoints.Count == 0) continue;
                Vector2 sp = s.transform.position;
                int wp = s.NextWaypoint;
                int seg = 0; Vector2 dp = pts[0];
                bool entered = false;
                for (float t = 0f; t < 12f; t += dt)
                {
                    // diver along the polyline
                    float step = speed * dt;
                    while (step > 0f && seg < pts.Count - 1)
                    {
                        float left = Vector2.Distance(dp, pts[seg + 1]);
                        if (left <= step) { dp = pts[seg + 1]; seg++; step -= left; }
                        else { dp = Vector2.MoveTowards(dp, pts[seg + 1], step); step = 0f; }
                    }
                    bool inZone = InSharkZone(dp);
                    if (inZone) entered = true;
                    if ((entered && !inZone) || seg >= pts.Count - 1) break;
                    // shark along its patrol
                    float sstep = s.Spec.patrolSpeed * dt;
                    Vector2 target = s.waypoints[wp];
                    sp = Vector2.MoveTowards(sp, target, sstep);
                    sp.y = Mathf.Min(sp.y, s.DeepTopY - s.HalfHeight);
                    if (Vector2.Distance(sp, target) < 0.1f) wp = (wp + 1) % s.waypoints.Count;
                    if (t >= s.CooldownRemaining && Vector2.Distance(sp, dp) < Notice + margin) return false;
                }
            }
            return true;
        }

        public float MaxSharkWait = 9f;

        /// <summary>Breath seconds a path costs at the current swim speed (no hazard penalty).</summary>
        public float PathBreath(List<Vector2Int> path)
        {
            float t = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2Int d = path[i] - path[i - 1];
                float len = d.x != 0 && d.y != 0 ? 1.41421356f : 1f;
                t += len / gm.Run.SwimSpeed * ZoneMult(path[i].y + 1);
            }
            return t;
        }

        public Vector2Int CurrentBlock()
        {
            var b = BlockGraph.BlockAt(Pos);
            if (Graph.Reached(b)) return b;
            Vector2Int best = Graph.Start;
            float bd = float.MaxValue;
            for (int dx = -3; dx <= 3; dx++)
                for (int dy = -3; dy <= 3; dy++)
                {
                    var n = new Vector2Int(b.x + dx, b.y + dy);
                    if (!Graph.Reached(n)) continue;
                    float d = Vector2.Distance(BlockGraph.BlockCenter(n), Pos);
                    if (d < bd) { bd = d; best = n; }
                }
            return best;
        }

        /// <summary>A path from the current block to the nearest of the targets, avoiding jellyfish. Null when none.</summary>
        public List<Vector2Int> PathTo(ICollection<Vector2Int> targets, Vector2Int? from = null)
        {
            var path = new List<Vector2Int>();
            float c = Graph.ShortestPath(from ?? CurrentBlock(), targets, gm.Run.SwimSpeed, ZoneMult, path, HazardCost);
            return float.IsInfinity(c) ? null : path;
        }

        public List<Vector2Int> HomePath(Vector2Int from) => PathTo(new[] { Graph.Start, Graph.Start + Vector2Int.right, Graph.Start + Vector2Int.left }, from);

        public List<Vector2Int> BlocksFor(Vector2 world) => Graph.BlocksContaining(LevelData.WorldToTile(world + new Vector2(0f, 0.3f)));

        /// <summary>Follows a block path. Stops when the mode leaves Dive, abort() is true, or the diver is stuck.</summary>
        public IEnumerator Follow(List<Vector2Int> path, Func<bool> abort = null, Vector2? finalPoint = null, bool gate = true)
        {
            LastAbort = null;
            if (path == null) { LastAbort = "no path"; yield break; }
            int i = 0;
            float lastProgress = Time.time;
            float bestDist = float.MaxValue;
            while (true)
            {
                if (gm.Mode != GameMode.Dive) { LastAbort = "mode " + gm.Mode; break; }
                if (abort != null && abort()) { LastAbort = "abort"; break; }
                bool last = i >= path.Count - 1;
                Vector2 target = last && finalPoint.HasValue ? finalPoint.Value : BlockGraph.BlockCenter(path[Mathf.Min(i, path.Count - 1)]);
                Vector2 d = target - Pos;
                float dist = d.magnitude;
                if (!last && dist < 0.7f) { i++; bestDist = float.MaxValue; continue; }
                if (last && dist < 0.25f) break;
                // the shark gate: outside the zone and about to enter it, hold until the shark is far away
                if (gate && !InSharkZone(Pos) && InSharkZone(target) && !CrossingSafe(path, i, finalPoint))
                {
                    float waitEnd = Time.time + MaxSharkWait;
                    Input.move = Vector2.zero;
                    gm.Log("QA_WAIT", "shark gate");
                    while (gm.Mode == GameMode.Dive && !CrossingSafe(path, i, finalPoint) && Time.time < waitEnd) yield return null;
                    if (gm.Mode != GameMode.Dive) { LastAbort = "mode " + gm.Mode; break; }
                    if (!CrossingSafe(path, i, finalPoint)) { LastAbort = "shark"; break; }
                    lastProgress = Time.time;
                    continue;
                }
                if (dist < bestDist - 0.05f) { bestDist = dist; lastProgress = Time.time; }
                if (Time.time - lastProgress > 2.5f) { LastAbort = "stuck"; break; }
                Input.move = d / Mathf.Max(dist, 0.6f);
                DodgeShark(d);
                yield return null;
            }
            Input.move = Vector2.zero;
        }

        /// <summary>During a warning or chase, steer away from the shark (keeping some of the way forward) and Kick.</summary>
        void DodgeShark(Vector2 toTarget)
        {
            foreach (var s in gm.sharks)
            {
                if (s == null || (s.State != SharkState.Chase && s.State != SharkState.Warning)) continue;
                Vector2 away = Pos - (Vector2)s.transform.position;
                if (away.magnitude > Notice + 2f) continue;
                Vector2 dir = (away.normalized * 1.4f + toTarget.normalized * 0.6f);
                if (dir.y < 0f && away.y > 0f) dir.y = 0.2f; // never dive back toward a shark below
                Input.move = dir.normalized;
                if (away.magnitude < 4.5f && gm.Run.Breath.Current > B.kick.breathCost + 4f) Input.Kick();
            }
        }

        public IEnumerator GoTo(Vector2 world, Func<bool> abort = null, bool gate = true)
        {
            var path = PathTo(BlocksFor(world));
            yield return Follow(path, abort, world, gate);
        }

        /// <summary>Swims back under the ladder and up to the surface, which enters Boat mode.</summary>
        public IEnumerator GoHome(bool gate = true)
        {
            var path = HomePath(CurrentBlock());
            yield return Follow(path, null, new Vector2(gm.ladderX, -0.9f), gate);
            float end = Time.time + 4f;
            while (gm.Mode == GameMode.Dive && Time.time < end)
            {
                Vector2 d = new Vector2(gm.ladderX, 0.2f) - Pos;
                Input.move = d.normalized;
                yield return null;
            }
            Input.move = Vector2.zero;
        }

        /// <summary>Breath cost estimate from a block to a target and back home.</summary>
        public float TripCost(Vector2Int from, List<Vector2Int> targetBlocks, out List<Vector2Int> outPath)
        {
            outPath = PathTo(targetBlocks, from);
            if (outPath == null) return float.PositiveInfinity;
            var back = HomePath(outPath[outPath.Count - 1]);
            if (back == null) return float.PositiveInfinity;
            return PathBreath(outPath) + PathBreath(back);
        }

        /// <summary>The closed oyster that is cheapest to reach now and still lets the diver get home with a margin. Null when none.</summary>
        public Oyster NextOyster(out List<Vector2Int> path)
        {
            path = null;
            var targets = new Dictionary<Vector2Int, Oyster>();
            foreach (var o in gm.oysters)
            {
                if (o == null || o.State != OysterState.Closed) continue;
                if (InSharkZone(o.transform.position)) continue;
                foreach (var b in BlocksFor((Vector2)o.transform.position + new Vector2(0f, 0.2f))) targets[b] = o;
            }
            if (targets.Count == 0) return null;
            var from = CurrentBlock();
            var p = PathTo(targets.Keys, from);
            if (p == null) return null;
            var o2 = targets[p[p.Count - 1]];
            var back = HomePath(p[p.Count - 1]);
            if (back == null) return null;
            float need = PathBreath(p) + PathBreath(back) + Margin + (Crosses(p) ? MaxSharkWait * 1.5f : 0f);
            if (need > gm.Run.Breath.Current) return null;
            path = p;
            return o2;
        }

        bool Crosses(List<Vector2Int> path)
        {
            foreach (var b in path) if (InSharkZone(BlockGraph.BlockCenter(b))) return true;
            return false;
        }

        /// <summary>Collects oysters until the basket is full or breath only covers the way home, then surfaces.</summary>
        public IEnumerator OysterTrip(int maxOysters = 99)
        {
            int taken = 0;
            while (gm.Mode == GameMode.Dive && !gm.Run.Basket.IsFull && taken < maxOysters)
            {
                var o = NextOyster(out var path);
                if (o == null) break;
                yield return Follow(path, () => o.State != OysterState.Closed, (Vector2)o.transform.position + new Vector2(0f, 0.45f));
                float end = Time.time + 1f;
                while (gm.Mode == GameMode.Dive && o.State == OysterState.Closed && Time.time < end)
                {
                    Input.move = ((Vector2)o.transform.position + new Vector2(0f, 0.4f) - Pos).normalized;
                    yield return null;
                }
                Input.move = Vector2.zero;
                taken++;
            }
            if (gm.Mode == GameMode.Dive) yield return GoHome();
        }

        /// <summary>Breath the trip to Al-Dana and back needs from the ladder at the current swim speed.</summary>
        public float DanaRoundTrip()
        {
            var D = Level.Find('D');
            if (D.Count == 0) return float.PositiveInfinity;
            return TripCost(Graph.Start, Graph.BlocksContaining(D[0]), out _);
        }

        // ------------------------------------------------------------------ Al-Dana: the shaft lane
        // The only way into the lower Deep is the shaft under the shark's patrol (P1 map, columns 41-45, rows 29-34).
        // The Dana trip crosses it on one straight vertical lane: it holds just outside the shark zone at the top
        // (or the bottom on the way back), forecasts the shark's patrol and the jellyfish, and crosses when the
        // forecast is clear. Holding there costs less breath than a wait inside the zone, and a straight lane
        // makes the forecast match what the diver actually does.

        public float LaneX = 43.5f;
        public float MaxLaneWait = 7.5f; // a little more than one patrol period (6.7 s)
        float laneTop = float.NaN, laneBottom = float.NaN;

        /// <summary>The hold points: the first points above and below the shark's notice range (plus 0.3) on x = LaneX,
        /// measured from the patrol route.</summary>
        void FindLaneEnds()
        {
            if (!float.IsNaN(laneTop)) return;
            bool inside = false;
            for (float y = -12f; y > -40f; y -= 0.05f)
            {
                bool z = false;
                foreach (var s in gm.sharks)
                    if (s != null && RouteDistance(s, new Vector2(LaneX, y)) < Notice + 0.3f) z = true;
                if (z && !inside) { laneTop = y + 0.05f; inside = true; }
                else if (!z && inside) { laneBottom = y; break; }
            }
            gm.Log("QA_LANE", $"x={LaneX:F1} top={laneTop:F2} bottom={laneBottom:F2}");
        }

        /// <summary>A jellyfish close to the diver now or in the next half second, or null.</summary>
        Jellyfish NearJelly(float within)
        {
            foreach (var j in gm.jellyfish)
                if (j != null && (Vector2.Distance(j.PredictPosition(0f), Pos) < within || Vector2.Distance(j.PredictPosition(0.5f), Pos) < within)) return j;
            return null;
        }

        float trackUntil, nextTrack;

        /// <summary>QA_TRACK lines (diver and shark positions) while crossing and for a few seconds after.</summary>
        void Track()
        {
            if (Time.time > trackUntil || Time.time < nextTrack) return;
            nextTrack = Time.time + 0.25f;
            var sb = new System.Text.StringBuilder();
            sb.Append($"diver={Pos.x:F1},{Pos.y:F1}");
            foreach (var s in gm.sharks)
                if (s != null) sb.Append($" shark={s.transform.position.x:F1},{s.transform.position.y:F1},{s.State},wp{s.NextWaypoint},cd{s.CooldownRemaining:F1}");
            gm.Log("QA_TRACK", sb.ToString());
        }

        /// <summary>Swims straight to a point, stepping aside from jellyfish; stops at the point, after `limit` seconds or on abort.</summary>
        IEnumerator Straight(Vector2 to, float limit, Func<bool> abort = null)
        {
            float end = Time.time + limit;
            while (gm.Mode == GameMode.Dive && Time.time < end && (abort == null || !abort()))
            {
                Vector2 d = to - Pos;
                if (d.magnitude < 0.3f) break;
                Vector2 dir = d.normalized;
                var j = NearJelly(1.8f);
                if (j != null)
                {
                    Vector2 away = Pos - j.PredictPosition(0.3f);
                    dir = (dir + away.normalized * 1.5f).normalized;
                }
                Input.move = dir;
                Track();
                yield return null;
            }
            Input.move = Vector2.zero;
        }

        /// <summary>Forecast for a swim from the diver along <paramref name="pts"/>: true when no shark can notice the
        /// diver and no jellyfish touches it on the way. Also returns the predicted time to the last point.</summary>
        public bool RouteSafe(IList<Vector2> pts, out float duration)
        {
            const float dt = 0.05f, margin = 0.6f, jellyClearX = 0.8f, jellyClearY = 1.3f;
            float speed = gm.Run.SwimSpeed * 0.95f;
            Vector2 dp = Pos, v = Diver.Body.linearVelocity;
            duration = 0f;
            var sp = new List<Vector2>();
            var wps = new List<int>();
            foreach (var s in gm.sharks)
            {
                if (s == null) { sp.Add(Vector2.zero); wps.Add(-1); continue; }
                if (s.State == SharkState.Warning || s.State == SharkState.Chase) return false;
                sp.Add(s.transform.position);
                wps.Add(s.State == SharkState.Return ? NearestIndex(s) : s.NextWaypoint);
            }
            int seg = 0;
            for (float t = 0f; t < 14f; t += dt)
            {
                Vector2 to = pts[seg] - dp;
                if (to.magnitude < 0.3f)
                {
                    if (++seg >= pts.Count) { duration = t; return true; }
                    to = pts[seg] - dp;
                }
                v = Vector2.MoveTowards(v, to.normalized * speed, B.movement.acceleration * dt);
                dp += v * dt;
                for (int k = 0; k < gm.sharks.Count; k++)
                {
                    var s = gm.sharks[k];
                    if (s == null || s.waypoints.Count == 0) continue;
                    Vector2 target = s.waypoints[wps[k]];
                    Vector2 n = Vector2.MoveTowards(sp[k], target, s.Spec.patrolSpeed * dt);
                    n.y = Mathf.Min(n.y, s.DeepTopY - s.HalfHeight);
                    sp[k] = n;
                    if (Vector2.Distance(n, target) < 0.1f) wps[k] = (wps[k] + 1) % s.waypoints.Count;
                    float d = Vector2.Distance(n, dp);
                    if (d < 2.2f) return false; // contact
                    if (t >= s.CooldownRemaining && d < Notice + margin) return false;
                }
                foreach (var j in gm.jellyfish)
                {
                    if (j == null) continue;
                    // the bell and tentacles are tall and narrow: an ellipse around the jellyfish
                    Vector2 r = dp - j.PredictPosition(t);
                    if ((r.x * r.x) / (jellyClearX * jellyClearX) + (r.y * r.y) / (jellyClearY * jellyClearY) < 1f) return false;
                }
            }
            return false;
        }

        static int NearestIndex(Shark s)
        {
            int best = 0;
            for (int i = 1; i < s.waypoints.Count; i++)
                if (Vector2.Distance(s.transform.position, s.waypoints[i]) < Vector2.Distance(s.transform.position, s.waypoints[best])) best = i;
            return best;
        }

        /// <summary>Holds at <paramref name="hold"/> until the forecast for the route is clear (or the wait or the
        /// breath runs out), then swims the route point by point, kicking away if a shark still notices the diver.
        /// <paramref name="reserve"/> is the breath the rest of the trip needs after the route.</summary>
        IEnumerator CrossRoute(string label, Vector2 hold, IList<Vector2> route, float maxWait, float reserve)
        {
            float waitStart = Time.time;
            bool safe = RouteSafe(route, out float dur);
            if (!safe) gm.Log("QA_WAIT", label);
            while (gm.Mode == GameMode.Dive && !safe && Time.time - waitStart < maxWait)
            {
                Vector2 h = hold - Pos;
                Vector2 move = h.magnitude > 0.2f ? h.normalized * Mathf.Min(1f, h.magnitude) : Vector2.zero;
                var j = NearJelly(1.8f);
                if (j != null) move = (Pos - j.PredictPosition(0.3f)).normalized;
                Input.move = move;
                // stop waiting while there is still breath for the route (about 3 s in the Deep) and the rest
                if (gm.Run.Breath.Current < reserve + 6f) break;
                yield return null;
                safe = RouteSafe(route, out dur);
            }
            if (gm.Mode != GameMode.Dive) yield break;
            trackUntil = Time.time + 9f;
            nextTrack = 0f;
            Track();
            gm.Log("QA_CROSS", $"{label} wait={Time.time - waitStart:F1} forecast={(safe ? "clear" : "forced")} eta={dur:F1} breath={gm.Run.Breath.Current:F1}");
            float end = Time.time + 12f;
            int seg = 0;
            float best = float.MaxValue, lastProgress = Time.time;
            while (gm.Mode == GameMode.Dive && Time.time < end && seg < route.Count)
            {
                Vector2 d = route[seg] - Pos;
                if (d.magnitude < 0.35f) { seg++; best = float.MaxValue; lastProgress = Time.time; continue; }
                if (d.magnitude < best - 0.05f) { best = d.magnitude; lastProgress = Time.time; }
                if (Time.time - lastProgress > 0.6f) { gm.Log("QA_CROSS", "stuck, leaving the route"); break; }
                Input.move = d.normalized;
                foreach (var s in gm.sharks)
                {
                    if (s == null || (s.State != SharkState.Chase && s.State != SharkState.Warning)) continue;
                    if (Vector2.Distance(s.transform.position, Pos) < Notice + 2f && gm.Run.Breath.Current > B.kick.breathCost + reserve) Input.Kick();
                }
                Track();
                yield return null;
            }
            Input.move = Vector2.zero;
        }

        /// <summary>The Dana trip: along the surface to x = 46.5 (breath refills there, so the wait costs nothing),
        /// down a route clear of both jellyfish and through the shaft when the forecast is clear, to the clam and
        /// the Deep vent, then back up the same route to the surface and home along it.</summary>
        public IEnumerator DanaTrip()
        {
            if (gm.clam == null) yield break;
            FindLaneEnds();
            var surface = new Vector2(46.5f, -0.2f);
            var mid1 = new Vector2(46.5f, -21f);   // right of the jellyfish at (41,19), above the shark's reach
            var mid2 = new Vector2(LaneX, -24f);   // into the shark room above the shaft
            var bottom = new Vector2(LaneX, laneBottom);

            yield return Straight(new Vector2(gm.ladderX + 1f, -0.2f), 3f);
            yield return Straight(surface, 10f);
            if (gm.Mode != GameMode.Dive) yield break;
            yield return CrossRoute("down", surface, new[] { mid1, mid2, bottom }, 20f, 0f);
            if (gm.Mode != GameMode.Dive) yield break;

            Vector2 clamPoint = (Vector2)gm.clam.transform.position + new Vector2(0f, 0.6f);
            yield return GoTo(clamPoint, () => gm.Run.CarryingDana, false);
            float end = Time.time + 1.5f;
            while (gm.Mode == GameMode.Dive && !gm.Run.CarryingDana && Time.time < end)
            {
                Input.move = (clamPoint - Pos).normalized;
                yield return null;
            }
            Input.move = Vector2.zero;
            if (gm.Mode != GameMode.Dive) yield break;

            foreach (var v in gm.vents)
            {
                if (v == null || !v.Active) continue;
                if (Bootstrap.Db.Balance.zones.ZoneAtY(v.transform.position.y) != Zone.Deep) continue;
                gm.Log("QA_VENT", "deep vent on the way back");
                yield return GoTo((Vector2)v.transform.position + new Vector2(0.5f, 1.2f), () => !v.Active, false);
                break;
            }
            if (gm.Mode != GameMode.Dive) yield break;
            yield return GoTo(bottom, null, false);
            if (gm.Mode != GameMode.Dive) yield break;
            // reserve: about 2 s up the shaft at 2x and 4 s to the surface at 1.5x
            yield return CrossRoute("up", bottom, new[] { mid2, mid1, surface }, MaxLaneWait, 10f);
            // home along the surface, where the breath refills
            if (gm.Mode == GameMode.Dive) yield return Straight(new Vector2(gm.ladderX, -0.2f), 12f);
            if (gm.Mode == GameMode.Dive) yield return GoHome(false);
        }
    }
}
