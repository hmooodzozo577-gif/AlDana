using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    // Plain data classes filled from the JSON specs (Tools/data or the design package specs/).
    // No gameplay number lives in code: every value below is written by the parsers from JSON.

    [Serializable]
    public class MovementSettings
    {
        public float swimSpeed, acceleration, linearDamping, maxTiltDeg;
    }

    [Serializable]
    public class KickSettings
    {
        public float speedMultiplier, duration, breathCost, cooldown;
    }

    [Serializable]
    public class BreathSettings
    {
        public float baseSeconds, drainPerSecond, multShallows, multMiddle, multDeep;
        public float surfaceRefillFraction, warningFraction, surfaceBand;

        public float Multiplier(Zone z) => z == Zone.Shallows ? multShallows : z == Zone.Middle ? multMiddle : multDeep;
    }

    [Serializable]
    public class ZoneSettings
    {
        public float metresPerUnit, shallowsMaxDepth, middleMaxDepth, deepMaxDepth;

        /// <summary>Depth in metres = -y × metresPerUnit (D7); 0 at and above the surface.</summary>
        public float DepthAt(float y) => Mathf.Max(0f, -y * metresPerUnit);

        public Zone ZoneAtDepth(float metres) => metres < shallowsMaxDepth ? Zone.Shallows : metres < middleMaxDepth ? Zone.Middle : Zone.Deep;

        public Zone ZoneAtY(float y) => ZoneAtDepth(DepthAt(y));

        /// <summary>Zone of a map row (row r spans y from -(r+1) to -r).</summary>
        public Zone ZoneOfRow(int row) => ZoneAtDepth((row + 0.5f) * metresPerUnit);

        /// <summary>World y of the top of the zone (0 for the Shallows).</summary>
        public float TopY(Zone z) => z == Zone.Shallows ? 0f : z == Zone.Middle ? -shallowsMaxDepth / metresPerUnit : -middleMaxDepth / metresPerUnit;
    }

    [Serializable]
    public class LivesSettings
    {
        public int perRun;
        public float invulnerabilityAfterFaint, faintFade;
    }

    [Serializable]
    public class OysterSettings
    {
        public float openTime, regrowTime;
    }

    [Serializable]
    public class PearlValues
    {
        public int small, large, rare;
        public int Value(PearlType t) => t == PearlType.Small ? small : t == PearlType.Large ? large : t == PearlType.Rare ? rare : 0;
    }

    [Serializable]
    public class BoatSettings
    {
        public float ladderRadius, rearmDepth, rearmDistance, saleTickSeconds;
    }

    [Serializable]
    public class VentSettings
    {
        public float restoreFraction, rest;
    }

    [Serializable]
    public class ScoreSettings
    {
        public int perLifeLeft, alDana;
    }

    [Serializable]
    public class BalanceData
    {
        public int version;
        public MovementSettings movement = new MovementSettings();
        public KickSettings kick = new KickSettings();
        public BreathSettings breath = new BreathSettings();
        public ZoneSettings zones = new ZoneSettings();
        public LivesSettings lives = new LivesSettings();
        public OysterSettings oysters = new OysterSettings();
        public PearlValues pearls = new PearlValues();
        public BoatSettings boat = new BoatSettings();
        public VentSettings vent = new VentSettings();
        public ScoreSettings score = new ScoreSettings();
        public float sceneFade;
    }

    [Serializable]
    public class LootRow
    {
        public Zone zone;
        public float empty, small, large, rare;
        public float Total => empty + small + large + rare;

        public float Chance(PearlType t) => t == PearlType.None ? empty : t == PearlType.Small ? small : t == PearlType.Large ? large : rare;
    }

    [Serializable]
    public class UpgradeDef
    {
        public UpgradeId id;
        public string name, effect, unit;
        public float baseValue;
        public float[] levels = new float[0];
        public int[] prices = new int[0];

        public int MaxLevel => Mathf.Min(levels.Length, prices.Length);
        public float ValueAt(int level) => level <= 0 ? baseValue : levels[Mathf.Min(level, levels.Length) - 1];
    }

    [Serializable]
    public class TipDef
    {
        public string id, trigger, keyboard, gamepad;
    }

    [Serializable]
    public class SharkSpecData
    {
        public string id, rig, zone, onTouch, behaviour;
        public float patrolSpeed, noticeRadius, warning, chaseSpeed, chaseMax, cooldown;
        public float tailWagDeg, tailHzPatrol, tailHzChase, jawOpenDeg;
        public string sfxWarning, sfxChase, sfxBite;
    }

    [Serializable]
    public class JellyfishSpecData
    {
        public string id, rig, zone, onTouch, behaviour;
        public float bobAmplitude, bobPeriod, driftRange, driftSpeed, stingFraction, knockback, invulnerability, hitboxFraction;
        public float tentacleSwayDeg, tentacleHz, bellPulse;
        public string sfxSting;
    }

    /// <summary>Turns the spec JSON into the data classes above. Shared by the editor importer, the tests and the QA tools.</summary>
    public static class SpecParser
    {
        public static BalanceData ParseBalance(Dictionary<string, object> j)
        {
            const string c = "balance.json";
            var b = new BalanceData { version = j.I("version", 1) };
            var m = j.Obj("movement");
            b.movement.swimSpeed = m.Req("swimSpeed", c);
            b.movement.acceleration = m.Req("acceleration", c);
            b.movement.linearDamping = m.Req("linearDamping", c);
            b.movement.maxTiltDeg = m.Req("maxTiltDeg", c);
            var k = j.Obj("kick");
            b.kick.speedMultiplier = k.Req("speedMultiplier", c);
            b.kick.duration = k.Req("duration", c);
            b.kick.breathCost = k.Req("breathCost", c);
            b.kick.cooldown = k.Req("cooldown", c);
            var br = j.Obj("breath");
            b.breath.baseSeconds = br.Req("base", c);
            b.breath.drainPerSecond = br.Req("drainPerSecond", c);
            var zm = br.Obj("zoneMultipliers");
            b.breath.multShallows = zm.Req("shallows", c);
            b.breath.multMiddle = zm.Req("middle", c);
            b.breath.multDeep = zm.Req("deep", c);
            b.breath.surfaceRefillFraction = br.Req("surfaceRefillFractionPerSecond", c);
            b.breath.warningFraction = br.Req("warningFraction", c);
            b.breath.surfaceBand = br.Req("surfaceBand", c);
            var z = j.Obj("zones");
            b.zones.metresPerUnit = z.Req("metresPerUnit", c);
            b.zones.shallowsMaxDepth = z.Req("shallowsMaxDepth", c);
            b.zones.middleMaxDepth = z.Req("middleMaxDepth", c);
            b.zones.deepMaxDepth = z.Req("deepMaxDepth", c);
            var l = j.Obj("lives");
            b.lives.perRun = (int)l.Req("perRun", c);
            b.lives.invulnerabilityAfterFaint = l.Req("invulnerabilityAfterFaint", c);
            b.lives.faintFade = l.Req("faintFade", c);
            var o = j.Obj("oysters");
            b.oysters.openTime = o.Req("openTime", c);
            b.oysters.regrowTime = o.Req("regrowTime", c);
            var p = j.Obj("pearls");
            b.pearls.small = (int)p.Req("small", c);
            b.pearls.large = (int)p.Req("large", c);
            b.pearls.rare = (int)p.Req("rare", c);
            var bo = j.Obj("boat");
            b.boat.ladderRadius = bo.Req("ladderRadius", c);
            b.boat.rearmDepth = bo.Req("rearmDepth", c);
            b.boat.rearmDistance = bo.Req("rearmDistance", c);
            b.boat.saleTickSeconds = bo.Req("saleTickSeconds", c);
            var v = j.Obj("vent");
            b.vent.restoreFraction = v.Req("restoreFraction", c);
            b.vent.rest = v.Req("rest", c);
            var s = j.Obj("score");
            b.score.perLifeLeft = (int)s.Req("perLifeLeft", c);
            b.score.alDana = (int)s.Req("alDana", c);
            b.sceneFade = j.Obj("flow").Req("sceneFade", c);
            return b;
        }

        public static LootRow[] ParseLoot(Dictionary<string, object> j)
        {
            var rows = new List<LootRow>();
            foreach (var item in j.Arr("zones") ?? new List<object>())
            {
                var r = item as Dictionary<string, object>;
                if (r == null) continue;
                if (!ZoneNames.TryParse(r.Str("zone"), out Zone zone)) throw new FormatException("loot.json: unknown zone " + r.Str("zone"));
                rows.Add(new LootRow
                {
                    zone = zone,
                    empty = r.Req("empty", "loot.json"),
                    small = r.Req("small", "loot.json"),
                    large = r.Req("large", "loot.json"),
                    rare = r.Req("rare", "loot.json"),
                });
            }
            return rows.ToArray();
        }

        public static UpgradeDef[] ParseUpgrades(Dictionary<string, object> j)
        {
            var list = new List<UpgradeDef>();
            foreach (var item in j.Arr("upgrades") ?? new List<object>())
            {
                var u = item as Dictionary<string, object>;
                if (u == null) continue;
                string id = (u.Str("id") ?? "").ToLowerInvariant();
                UpgradeId uid = id == "lungs" ? UpgradeId.Lungs : id == "dayyin" ? UpgradeId.Dayyin : id == "swimming" || id == "swim" ? UpgradeId.Swimming
                    : throw new FormatException("upgrades.json: unknown upgrade " + id);
                list.Add(new UpgradeDef
                {
                    id = uid,
                    name = u.Str("name", id),
                    effect = u.Str("effect", ""),
                    unit = u.Str("unit", ""),
                    baseValue = u.Req("base", "upgrades.json"),
                    levels = u.Arr("levels").Floats(),
                    prices = u.Arr("prices").Ints(),
                });
            }
            list.Sort((a, b) => a.id.CompareTo(b.id));
            return list.ToArray();
        }

        public static TipDef[] ParseTips(Dictionary<string, object> j)
        {
            var list = new List<TipDef>();
            foreach (var item in j.Arr("tips") ?? new List<object>())
            {
                var t = item as Dictionary<string, object>;
                if (t == null) continue;
                string text = t.Str("text");
                list.Add(new TipDef
                {
                    id = t.Str("id"),
                    trigger = t.Str("trigger"),
                    keyboard = t.Str("keyboard", text),
                    gamepad = t.Str("gamepad", t.Str("keyboard", text)),
                });
            }
            return list.ToArray();
        }

        public static SharkSpecData ParseShark(Dictionary<string, object> j)
        {
            const string c = "shark.json";
            var pr = j.Obj("procedural");
            var sfx = j.Obj("sfx");
            return new SharkSpecData
            {
                id = j.Str("id", "shark"), rig = j.Str("rig", "shark"), zone = j.Str("zone", "deep"),
                onTouch = j.Str("onTouch", "faint"), behaviour = j.Str("behaviour", ""),
                patrolSpeed = j.Req("patrolSpeed", c), noticeRadius = j.Req("noticeRadius", c), warning = j.Req("warning", c),
                chaseSpeed = j.Req("chaseSpeed", c), chaseMax = j.Req("chaseMax", c), cooldown = j.Req("cooldown", c),
                tailWagDeg = pr.F("tailWagDeg", 0), tailHzPatrol = pr.F("tailHzPatrol", 0), tailHzChase = pr.F("tailHzChase", 0), jawOpenDeg = pr.F("jawOpenDeg", 0),
                sfxWarning = sfx.Str("warning", ""), sfxChase = sfx.Str("chase", ""), sfxBite = sfx.Str("bite", ""),
            };
        }

        public static JellyfishSpecData ParseJellyfish(Dictionary<string, object> j)
        {
            const string c = "jellyfish.json";
            var pr = j.Obj("procedural");
            var sfx = j.Obj("sfx");
            return new JellyfishSpecData
            {
                id = j.Str("id", "jellyfish"), rig = j.Str("rig", "jellyfish"), zone = j.Str("zone", "middle,deep"),
                onTouch = j.Str("onTouch", "sting"), behaviour = j.Str("behaviour", ""),
                bobAmplitude = j.Req("bobAmplitude", c), bobPeriod = j.Req("bobPeriod", c),
                driftRange = j.Req("driftRange", c), driftSpeed = j.Req("driftSpeed", c),
                stingFraction = j.Req("stingFraction", c), knockback = j.Req("knockback", c),
                invulnerability = j.Req("invulnerability", c), hitboxFraction = j.Req("hitboxFraction", c),
                tentacleSwayDeg = pr.F("tentacleSwayDeg", 0), tentacleHz = pr.F("tentacleHz", 0), bellPulse = pr.F("bellPulse", 0),
                sfxSting = sfx.Str("sting", ""),
            };
        }
    }
}
