using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The sea map (B5): sea.txt parsed into a 64 × 40 grid plus sea.meta.json.
    /// Row 0 is under the surface: row r covers y from -(r+1) to -r; column c covers x from c to c+1.
    /// </summary>
    public sealed class LevelData
    {
        public const int Cols = 64, Rows = 40;
        public const char Solid = '#';

        public readonly char[,] tiles = new char[Cols, Rows];
        public string id = "sea", name = "The Pearl Banks";
        public float boatX, ladderX;
        public string musicDive = "mus_dive", musicBoat = "mus_boat", ambSurface = "amb_surface", ambUnderwater = "amb_underwater";
        public readonly List<(string layer, float factor)> parallax = new List<(string, float)>();
        public readonly List<JellyDef> jellyfish = new List<JellyDef>();
        public readonly List<SharkDef> sharks = new List<SharkDef>();
        public Vector2 boundsMin = new Vector2(0, -40), boundsMax = new Vector2(64, 6);
        public readonly List<string> parseErrors = new List<string>();

        public struct JellyDef { public Vector2Int tile; public float driftX; }
        public struct SharkDef { public Vector2Int tile; public List<Vector2Int> waypoints; }

        public static LevelData Parse(string map, string metaJson)
        {
            var d = new LevelData();
            var lines = map.Replace("\r", "").Split('\n');
            var rows = new List<string>();
            foreach (var l in lines) rows.Add(l);
            while (rows.Count > 0 && rows[rows.Count - 1].Length == 0) rows.RemoveAt(rows.Count - 1);
            if (map.Contains("\t")) d.parseErrors.Add("tabs are not allowed");
            if (rows.Count != Rows) d.parseErrors.Add($"map has {rows.Count} rows, expected {Rows}");
            for (int r = 0; r < Rows; r++)
            {
                string line = r < rows.Count ? rows[r] : "";
                if (r < rows.Count && line.Length != Cols) d.parseErrors.Add($"row {r} has {line.Length} columns, expected {Cols}");
                for (int c = 0; c < Cols; c++) d.tiles[c, r] = c < line.Length ? line[c] : Solid;
            }

            var meta = MiniJson.ParseObject(metaJson);
            d.id = meta.Str("id", "sea");
            d.name = meta.Str("name", "The Pearl Banks");
            var boat = meta.Obj("boat");
            d.boatX = boat.F("x", 24.5f);
            d.ladderX = boat.F("ladderX", 26f);
            var music = meta.Obj("music");
            if (music != null) { d.musicDive = music.Str("dive", d.musicDive); d.musicBoat = music.Str("boat", d.musicBoat); }
            var amb = meta.Obj("ambience");
            if (amb != null) { d.ambSurface = amb.Str("surface", d.ambSurface); d.ambUnderwater = amb.Str("underwater", d.ambUnderwater); }
            foreach (var o in meta.Arr("parallax") ?? new List<object>())
                if (o is Dictionary<string, object> p) d.parallax.Add((p.Str("layer"), p.F("factor")));
            foreach (var o in meta.Arr("jellyfish") ?? new List<object>())
                if (o is Dictionary<string, object> j)
                    d.jellyfish.Add(new JellyDef { tile = Tile(j.Arr("tile")), driftX = j.F("driftX", float.NaN) });
            foreach (var o in meta.Arr("sharks") ?? new List<object>())
                if (o is Dictionary<string, object> s)
                {
                    var wps = new List<Vector2Int>();
                    foreach (var w in s.Arr("waypoints") ?? new List<object>()) wps.Add(Tile(w as List<object>));
                    d.sharks.Add(new SharkDef { tile = Tile(s.Arr("tile")), waypoints = wps });
                }
            var cb = meta.Obj("cameraBounds");
            if (cb != null)
            {
                var mn = cb.Arr("min"); var mx = cb.Arr("max");
                if (mn != null && mn.Count == 2) d.boundsMin = new Vector2((float)(double)mn[0], (float)(double)mn[1]);
                if (mx != null && mx.Count == 2) d.boundsMax = new Vector2((float)(double)mx[0], (float)(double)mx[1]);
            }
            return d;
        }

        static Vector2Int Tile(List<object> a) => a != null && a.Count >= 2 ? new Vector2Int((int)(double)a[0], (int)(double)a[1]) : new Vector2Int(-1, -1);

        public char At(int c, int r) => c < 0 || c >= Cols || r < 0 || r >= Rows ? Solid : tiles[c, r];
        public bool IsSolid(int c, int r) => At(c, r) == Solid;
        public int LadderColumn => Mathf.FloorToInt(ladderX);

        public List<Vector2Int> Find(char ch)
        {
            var list = new List<Vector2Int>();
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    if (tiles[c, r] == ch) list.Add(new Vector2Int(c, r));
            return list;
        }

        /// <summary>World centre of a tile.</summary>
        public static Vector2 TileCenter(int c, int r) => new Vector2(c + 0.5f, -r - 0.5f);

        /// <summary>World point where a seabed item sits: the bottom centre of its tile (the top of the solid tile below).</summary>
        public static Vector2 TileGround(int c, int r) => new Vector2(c + 0.5f, -r - 1f);

        public static Vector2Int WorldToTile(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(-p.y));

        public static int RowZoneIndex(int row) => row <= 9 ? 0 : row <= 24 ? 1 : 2;
    }

    /// <summary>
    /// The 2 × 2 block graph of B5: a block (c, r) covers tiles c..c+1 and rows r..r+1 and is open when all four are open.
    /// Used by the validator (flood fill, breath estimate) and by the QA autopilot (paths).
    /// </summary>
    public sealed class BlockGraph
    {
        readonly LevelData level;
        public readonly bool[,] open = new bool[LevelData.Cols - 1, LevelData.Rows - 1];
        public readonly bool[,] reached = new bool[LevelData.Cols - 1, LevelData.Rows - 1];
        public Vector2Int Start { get; private set; }
        public int ReachedCount { get; private set; }

        public BlockGraph(LevelData l)
        {
            level = l;
            for (int c = 0; c < LevelData.Cols - 1; c++)
                for (int r = 0; r < LevelData.Rows - 1; r++)
                    open[c, r] = !l.IsSolid(c, r) && !l.IsSolid(c + 1, r) && !l.IsSolid(c, r + 1) && !l.IsSolid(c + 1, r + 1);
            Start = new Vector2Int(l.LadderColumn - 1, 0);
            FloodFill();
        }

        public bool Valid(Vector2Int b) => b.x >= 0 && b.y >= 0 && b.x < LevelData.Cols - 1 && b.y < LevelData.Rows - 1;
        public bool Reached(Vector2Int b) => Valid(b) && reached[b.x, b.y];

        void FloodFill()
        {
            if (!Valid(Start) || !open[Start.x, Start.y]) return;
            var stack = new Stack<Vector2Int>();
            stack.Push(Start);
            reached[Start.x, Start.y] = true;
            ReachedCount = 1;
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (stack.Count > 0)
            {
                var b = stack.Pop();
                foreach (var d in dirs)
                {
                    var n = b + d;
                    if (!Valid(n) || reached[n.x, n.y] || !open[n.x, n.y]) continue;
                    reached[n.x, n.y] = true;
                    ReachedCount++;
                    stack.Push(n);
                }
            }
        }

        /// <summary>True when a reached block contains the tile.</summary>
        public bool TileReachable(Vector2Int t)
        {
            for (int dc = 0; dc <= 1; dc++)
                for (int dr = 0; dr <= 1; dr++)
                    if (Reached(new Vector2Int(t.x - dc, t.y - dr))) return true;
            return false;
        }

        public List<Vector2Int> BlocksContaining(Vector2Int t)
        {
            var list = new List<Vector2Int>();
            for (int dc = 0; dc <= 1; dc++)
                for (int dr = 0; dr <= 1; dr++)
                {
                    var b = new Vector2Int(t.x - dc, t.y - dr);
                    if (Reached(b)) list.Add(b);
                }
            return list;
        }

        /// <summary>World centre of a block (the shared corner of its four tiles).</summary>
        public static Vector2 BlockCenter(Vector2Int b) => new Vector2(b.x + 1f, -b.y - 1f);

        public static Vector2Int BlockAt(Vector2 world) => new Vector2Int(Mathf.FloorToInt(world.x - 0.5f), Mathf.FloorToInt(-world.y - 0.5f));

        /// <summary>
        /// Dijkstra over reached blocks with 8-directional steps (a diagonal needs both side blocks).
        /// Each step costs length ÷ speed × the multiplier of the zone of the deeper row of the block it enters.
        /// extraCost adds per-block cost (the autopilot uses it to keep away from hazards).
        /// </summary>
        public float ShortestPath(Vector2Int from, ICollection<Vector2Int> targets, float speed, Func<int, float> zoneMultForRow,
            List<Vector2Int> pathOut = null, Func<Vector2Int, float> extraCost = null)
        {
            int W = LevelData.Cols - 1, H = LevelData.Rows - 1;
            var dist = new float[W, H];
            var prev = new Vector2Int[W, H];
            for (int c = 0; c < W; c++) for (int r = 0; r < H; r++) { dist[c, r] = float.PositiveInfinity; prev[c, r] = new Vector2Int(-1, -1); }
            if (!Reached(from)) return float.PositiveInfinity;
            var targetSet = new HashSet<Vector2Int>(targets);
            var pq = new SortedSet<(float d, int c, int r)>();
            dist[from.x, from.y] = 0f;
            pq.Add((0f, from.x, from.y));
            while (pq.Count > 0)
            {
                var top = pq.Min;
                pq.Remove(top);
                var b = new Vector2Int(top.c, top.r);
                if (top.d > dist[b.x, b.y]) continue;
                if (targetSet.Contains(b))
                {
                    if (pathOut != null)
                    {
                        pathOut.Clear();
                        var p = b;
                        while (p.x >= 0) { pathOut.Add(p); p = prev[p.x, p.y]; }
                        pathOut.Reverse();
                    }
                    return top.d;
                }
                for (int dc = -1; dc <= 1; dc++)
                    for (int dr = -1; dr <= 1; dr++)
                    {
                        if (dc == 0 && dr == 0) continue;
                        var n = new Vector2Int(b.x + dc, b.y + dr);
                        if (!Reached(n)) continue;
                        if (dc != 0 && dr != 0 && (!Reached(new Vector2Int(b.x + dc, b.y)) || !Reached(new Vector2Int(b.x, b.y + dr)))) continue;
                        float len = dc != 0 && dr != 0 ? 1.41421356f : 1f;
                        float cost = len / speed * zoneMultForRow(n.y + 1);
                        if (extraCost != null) cost += extraCost(n);
                        float nd = top.d + cost;
                        if (nd < dist[n.x, n.y])
                        {
                            if (!float.IsPositiveInfinity(dist[n.x, n.y])) pq.Remove((dist[n.x, n.y], n.x, n.y));
                            dist[n.x, n.y] = nd;
                            prev[n.x, n.y] = b;
                            pq.Add((nd, n.x, n.y));
                        }
                    }
            }
            return float.PositiveInfinity;
        }
    }
}
