using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Builds the sea level (7.3) from sea.txt and sea.meta.json: the seabed Tilemap with RuleTiles (sand in rows 0–24,
    /// rock below) and a composite collider, the oysters, vents, clam, jellyfish, shark, decor and dhow, the underwater
    /// gradient from the B2 stops, DepthTint and the water surface. Art comes from the design import when present,
    /// otherwise from the placeholder (shapes stage) art.
    /// </summary>
    public static class LevelBuilder
    {
        public const string PrefabDir = "Assets/_Project/Prefabs";
        public const string TileDir = "Assets/_Project/Data/Tiles";
        public const string GeneratedDir = "Assets/_Project/Art/Generated";
        public const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        const int Border = 3;

        static Material unlit;
        public static Material Unlit => unlit != null ? unlit : unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);

        // ------------------------------------------------------------------ art lookup
        /// <summary>Design art (Art/&lt;category&gt;/&lt;design&gt;.png) when imported, else the placeholder sprite.</summary>
        public static Sprite Art(string category, string design, string placeholder)
        {
            var s = design != null ? SpriteSidecarPostprocessor.Load(category + "/" + design) : null;
            if (s == null) s = SpriteSidecarPostprocessor.Load("Placeholder/" + category + "/" + placeholder);
            if (s == null) Debug.LogWarning($"[LevelBuilder] missing sprite {category}/{design ?? placeholder}");
            return s;
        }

        public static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, string layer, int order = 0, Vector3? local = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local ?? Vector3.zero;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            if (Unlit != null) sr.sharedMaterial = Unlit;
            return sr;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>A fixed pseudo-random number per tile, so decor choices are the same on every build.</summary>
        static int Hash(int col, int row)
        {
            unchecked
            {
                uint h = (uint)(col * 73856093) ^ (uint)(row * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }

        /// <summary>Reads a {"loc_x": [x, y]} file (P3 prop locators) or a {"locators": {sprite: {...}}} file (P2 crew).</summary>
        static Dictionary<string, Vector2> Locators(string assetPath, string sprite = null)
        {
            var result = new Dictionary<string, Vector2>();
            if (!File.Exists(assetPath)) return result;
            var j = MiniJson.ParseObject(File.ReadAllText(assetPath));
            if (sprite != null) j = j.Obj("locators")?.Obj(sprite);
            if (j == null) return result;
            foreach (var kv in j)
                if (kv.Value is List<object> l && l.Count >= 2)
                    result[kv.Key] = new Vector2(Convert.ToSingle(l[0], System.Globalization.CultureInfo.InvariantCulture),
                                                 Convert.ToSingle(l[1], System.Globalization.CultureInfo.InvariantCulture));
            return result;
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            Directory.CreateDirectory(PrefabDir);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject Place(GameObject prefab, Transform parent, Vector2 pos, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = pos;
            if (name != null) go.name = name;
            return go;
        }

        // ------------------------------------------------------------------ prefabs
        public class Prefabs
        {
            public GameObject diver, oyster, clam, vent, jellyfish, shark, dhow;
            public GameObject[] seaweed, coral, fish, scatter;
        }

        public static Prefabs BuildPrefabs()
        {
            var p = new Prefabs();

            // diver: body centre origin, 1.6 × 0.6 (B1)
            var d = new GameObject("Diver");
            d.layer = Bootstrap.LayerDiver;
            var rb = d.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var cap = d.AddComponent<CapsuleCollider2D>();
            cap.direction = CapsuleDirection2D.Horizontal;
            cap.size = new Vector2(1.45f, 0.5f);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(d.transform, false);
            var dc = d.AddComponent<DiverController>();
            dc.visual = visual;
            Transform carry = null;
            if (RigBuilder.HasRig("diver"))
            {
                // P2 rig: one transform per part, the clips of diver.anim.json on an Animator, events to the router
                var rig = RigBuilder.Build("diver", visual, "Player", 0, Unlit);
                var ctrl = RigBuilder.BuildClips("diver", RigBuilder.AnimDir + "/diver.anim.json");
                var an = rig.gameObject.AddComponent<Animator>();
                an.runtimeAnimatorController = ctrl;
                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.gameObject.AddComponent<RigEventRouter>();
                var da = rig.gameObject.AddComponent<DiverAnimator>();
                da.diver = dc;
                dc.animator = da;
                carry = FindDeep(rig, "loc_basket");
            }
            else Sprite(visual, "Body", Art("Characters", null, "diver_placeholder"), "Player");
            if (carry == null)
            {
                carry = new GameObject("CarryPoint").transform;
                carry.SetParent(visual, false);
                carry.localPosition = new Vector3(-0.3f, -0.35f, 0f);
            }
            dc.carryPoint = carry;
            p.diver = SavePrefab(d, "Diver");

            // oyster: ground-contact origin, 0.6 wide
            var o = new GameObject("Oyster");
            o.layer = Bootstrap.LayerWorldTrigger;
            var ob = o.AddComponent<BoxCollider2D>();
            ob.isTrigger = true;
            ob.size = new Vector2(0.7f, 0.6f);
            ob.offset = new Vector2(0f, 0.3f);
            var os = o.AddComponent<Oyster>();
            os.art = Sprite(o.transform, "Art", Art("Props", "prop_oyster_closed", "prop_oyster_closed"), "Props");
            os.closed = Art("Props", "prop_oyster_closed", "prop_oyster_closed");
            os.openEmpty = Art("Props", "prop_oyster_open_empty", "prop_oyster_open_empty");
            os.openPearl = Art("Props", "prop_oyster_open_pearl", "prop_oyster_open_pearl");
            p.oyster = SavePrefab(o, "Oyster");

            // giant clam with Al-Dana
            var c = new GameObject("GiantClam");
            c.layer = Bootstrap.LayerWorldTrigger;
            var cb = c.AddComponent<BoxCollider2D>();
            cb.isTrigger = true;
            cb.size = new Vector2(1.5f, 1.0f);
            cb.offset = new Vector2(0f, 0.5f);
            var clam = c.AddComponent<GiantClam>();
            clam.closed = Art("Props", "prop_clam_closed", "prop_clam_closed");
            clam.open = Art("Props", "prop_clam_open", "prop_clam_open");
            clam.openEmpty = Art("Props", "prop_clam_open_empty", "prop_clam_open_empty");
            clam.art = Sprite(c.transform, "Art", clam.closed, "Props");
            var dana = new GameObject("AlDana").transform;
            dana.SetParent(c.transform, false);
            dana.localPosition = clam.danaRestLocal;
            Sprite(dana, "Glow", Art("Pickups", "pickup_al_dana_glow", "pickup_glow_dana"), "Pickups", 0);
            Sprite(dana, "Pearl", Art("Pickups", "pickup_al_dana", "pickup_al_dana"), "Pickups", 1);
            clam.dana = dana;
            p.clam = SavePrefab(c, "GiantClam");

            // air vent with a bubble column
            var v = new GameObject("AirVent");
            v.layer = Bootstrap.LayerWorldTrigger;
            var vb = v.AddComponent<BoxCollider2D>();
            vb.isTrigger = true;
            vb.size = new Vector2(1.0f, 2.2f);
            vb.offset = new Vector2(0f, 1.1f);
            var vent = v.AddComponent<AirVent>();
            vent.active = Art("Props", "prop_vent_active", "prop_vent_active");
            vent.resting = Art("Props", "prop_vent_resting", "prop_vent_resting");
            vent.art = Sprite(v.transform, "Art", vent.active, "Props");
            for (int i = 0; i < 8; i++) vent.bubbles.Add(Sprite(v.transform, "Bubble_" + i, Art("Props", null, "bubble"), "VFX").transform);
            p.vent = SavePrefab(v, "AirVent");

            // jellyfish: bell centre origin; hitbox covers the bell and the upper tentacles (~70 %)
            var j = new GameObject("Jellyfish");
            j.layer = Bootstrap.LayerHazard;
            var jrb = j.AddComponent<Rigidbody2D>();
            jrb.bodyType = RigidbodyType2D.Kinematic;
            var jc = j.AddComponent<CapsuleCollider2D>();
            jc.isTrigger = true;
            jc.direction = CapsuleDirection2D.Vertical;
            jc.size = new Vector2(0.7f, 1.2f);
            jc.offset = new Vector2(0f, -0.3f);
            var jf = j.AddComponent<Jellyfish>();
            if (RigBuilder.HasRig("jellyfish"))
            {
                var rig = RigBuilder.Build("jellyfish", j.transform, "Creatures", 0, Unlit);
                jf.bell = FindDeep(rig, "bell");
                for (int i = 1; i <= 4; i++) { var t = FindDeep(rig, "tentacle_" + i); if (t != null) jf.tentacles.Add(t); }
            }
            else
            {
                jf.bell = Sprite(j.transform, "Bell", Art("Creatures", null, "jelly_bell"), "Creatures", 1).transform;
                for (int i = 0; i < 4; i++)
                {
                    var t = Sprite(j.transform, "Tentacle_" + (i + 1), Art("Creatures", null, "jelly_tentacle"), "Creatures", 0,
                        new Vector3(-0.27f + i * 0.18f, -0.02f, 0f));
                    jf.tentacles.Add(t.transform);
                }
            }
            p.jellyfish = SavePrefab(j, "Jellyfish");

            // shark: body centre origin, 3.2 long
            var s = new GameObject("Shark");
            s.layer = Bootstrap.LayerHazard;
            var srb = s.AddComponent<Rigidbody2D>();
            srb.bodyType = RigidbodyType2D.Kinematic;
            var sc = s.AddComponent<CapsuleCollider2D>();
            sc.isTrigger = true;
            sc.direction = CapsuleDirection2D.Horizontal;
            sc.size = new Vector2(2.7f, 0.7f);
            var shark = s.AddComponent<Shark>();
            var sv = new GameObject("Visual").transform;
            sv.SetParent(s.transform, false);
            shark.visual = sv;
            if (RigBuilder.HasRig("shark"))
            {
                // the P2 shark faces left (mouth at x -1.5); the Visual faces right at scale +1, so mirror the rig once
                var mirror = new GameObject("Mirror").transform;
                mirror.SetParent(sv, false);
                mirror.localScale = new Vector3(-1f, 1f, 1f);
                var rig = RigBuilder.Build("shark", mirror, "Creatures", 0, Unlit);
                shark.tail = FindDeep(rig, "tail");
                shark.jaw = FindDeep(rig, "jaw");
                shark.jawSign = -1f;
                shark.mouth = FindDeep(rig, "loc_mouth");
            }
            else
            {
                Sprite(sv, "Body", Art("Creatures", null, "shark_body"), "Creatures", 1);
                shark.tail = Sprite(sv, "Tail", Art("Creatures", null, "shark_tail"), "Creatures", 0, new Vector3(-1.26f, 0f, 0f)).transform;
            }
            shark.warningMark = Sprite(s.transform, "WarningMark", Art("Props", null, "warning_mark"), "VFX", 0, new Vector3(0f, 1.1f, 0f)).transform;
            p.shark = SavePrefab(s, "Shark");

            // dhow at the waterline under the mast; crew on deck
            var b = new GameObject("Dhow");
            Sprite(b.transform, "Hull", Art("Props", "prop_dhow", "prop_dhow_placeholder"), "Boat", 0);
            var deck = Locators("Assets/_Project/Art/Props/prop_dhow.locators.json");
            Vector3 Spot(string loc, Vector3 fallback) => deck.TryGetValue(loc, out var v) ? (Vector3)v : fallback;
            var crew = b.AddComponent<DhowCrew>();
            crew.captain = Sprite(b.transform, "Crew_Captain", Art("Characters", "crew_captain_idle", "crew_captain_placeholder"), "Boat", 1, Spot("loc_captain", new Vector3(-2.0f, 0.62f, 0f)));
            crew.tawwash = Sprite(b.transform, "Crew_Tawwash", Art("Characters", "crew_tawwash_idle", "crew_tawwash_placeholder"), "Boat", 1, Spot("loc_tawwash", new Vector3(-0.9f, 0.66f, 0f)));
            crew.saib = Sprite(b.transform, "Crew_Saib", Art("Characters", "crew_saib_idle", "crew_saib_placeholder"), "Boat", 1, Spot("loc_saib", new Vector3(1.0f, 0.70f, 0f)));
            crew.captainIdle = crew.captain.sprite;
            crew.tawwashIdle = crew.tawwash.sprite;
            crew.saibIdle = crew.saib.sprite;
            crew.captainCheer = SpriteSidecarPostprocessor.Load("Characters/crew_captain_cheer");
            crew.tawwashCheer = SpriteSidecarPostprocessor.Load("Characters/crew_tawwash_cheer");
            crew.saibCheer = SpriteSidecarPostprocessor.Load("Characters/crew_saib_cheer");
            crew.saibPull = SpriteSidecarPostprocessor.Load("Characters/crew_saib_pull");
            p.dhow = SavePrefab(b, "Dhow");

            // decor: the P3 variants when imported (seaweed_1-3, coral_1-3, the P2 fish), else one placeholder each
            p.seaweed = Variants("Seaweed", "prop_seaweed_", 3, "decor_seaweed", DecorMotion.Kind.Sway, 6f, 0.9f);
            p.coral = Variants("Coral", "prop_coral_", 3, "decor_coral", DecorMotion.Kind.Sway, 0f, 0f);
            var fishArt = new List<Sprite>();
            foreach (var n in new[] { "fish_blue", "fish_gold", "fish_mint" })
            {
                var f = SpriteSidecarPostprocessor.Load("Creatures/" + n);
                if (f != null) fishArt.Add(f);
            }
            if (fishArt.Count == 0) fishArt.Add(Art("Props", null, "decor_fish"));
            p.fish = new GameObject[fishArt.Count];
            for (int k = 0; k < fishArt.Count; k++)
            {
                var fish = new GameObject("FishSchool");
                var fm = fish.AddComponent<DecorMotion>();
                fm.kind = DecorMotion.Kind.Swim;
                fm.amplitude = 1.5f;
                fm.speed = 0.5f;
                var fs = fishArt[k];
                Sprite(fish.transform, "Fish_1", fs, "Props", 2, new Vector3(0f, 0f, 0f));
                Sprite(fish.transform, "Fish_2", fs, "Props", 2, new Vector3(-0.45f, 0.22f, 0f));
                Sprite(fish.transform, "Fish_3", fs, "Props", 2, new Vector3(-0.4f, -0.2f, 0f));
                p.fish[k] = SavePrefab(fish, "FishSchool_" + (k + 1));
            }
            // small props scattered on open sand and rock tops (no gameplay)
            var scatter = new List<GameObject>();
            foreach (var n in new[] { "prop_shell_1", "prop_shell_2", "prop_shell_3", "prop_starfish", "prop_rock_s", "prop_rock_m", "prop_sea_fan", "prop_rock_l" })
            {
                var sp = SpriteSidecarPostprocessor.Load("Props/" + n);
                if (sp != null) scatter.Add(Decor("Scatter_" + n.Substring(5), sp, DecorMotion.Kind.Sway, 0f, 0f));
            }
            p.scatter = scatter.ToArray();
            return p;
        }

        static GameObject[] Variants(string name, string designPrefix, int count, string placeholder, DecorMotion.Kind kind, float amp, float speed)
        {
            var list = new List<GameObject>();
            for (int k = 1; k <= count; k++)
            {
                var sp = SpriteSidecarPostprocessor.Load("Props/" + designPrefix + k);
                if (sp != null) list.Add(Decor($"{name}_{k}", sp, kind, amp, speed));
            }
            if (list.Count == 0) list.Add(Decor(name, Art("Props", null, placeholder), kind, amp, speed));
            return list.ToArray();
        }

        static GameObject Decor(string name, Sprite sprite, DecorMotion.Kind kind, float amp, float speed)
        {
            var g = new GameObject(name);
            Sprite(g.transform, "Art", sprite, "Props", 1);
            if (amp > 0f)
            {
                var m = g.AddComponent<DecorMotion>();
                m.kind = kind;
                m.amplitude = amp;
                m.speed = speed;
            }
            return SavePrefab(g, name);
        }

        // ------------------------------------------------------------------ tiles
        /// <summary>A SeabedRuleTile with the 16 mask rules (N=1, E=2, S=4, W=8) for one skin.</summary>
        public static SeabedRuleTile BuildRuleTile(string skin)
        {
            Directory.CreateDirectory(TileDir);
            string path = $"{TileDir}/Tile_{skin}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<SeabedRuleTile>(path);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<SeabedRuleTile>();
                AssetDatabase.CreateAsset(tile, path);
            }
            var sprites = TileSprites(skin);
            tile.m_TilingRules.Clear();
            var positions = new List<Vector3Int> { new Vector3Int(0, 1, 0), new Vector3Int(1, 0, 0), new Vector3Int(0, -1, 0), new Vector3Int(-1, 0, 0) };
            for (int m = 0; m < 16; m++)
            {
                var rule = new RuleTile.TilingRule
                {
                    m_Sprites = new[] { sprites[m] },
                    m_ColliderType = Tile.ColliderType.Grid,
                    m_Output = RuleTile.TilingRuleOutput.OutputSprite.Single,
                    m_NeighborPositions = new List<Vector3Int>(positions),
                    m_Neighbors = new List<int> { (m & 1) != 0 ? 1 : 2, (m & 2) != 0 ? 1 : 2, (m & 4) != 0 ? 1 : 2, (m & 8) != 0 ? 1 : 2 },
                };
                tile.m_TilingRules.Add(rule);
            }
            tile.m_DefaultSprite = sprites[15];
            tile.m_DefaultColliderType = Tile.ColliderType.Grid;
            EditorUtility.SetDirty(tile);
            return tile;
        }

        /// <summary>The 16 autotile sprites of a skin: the design tileset (sliced) when imported, else the placeholder set.</summary>
        static Sprite[] TileSprites(string skin)
        {
            var result = new Sprite[16];
            for (int m = 0; m < 16; m++)
            {
                // P3 tiles: Art/Tiles/<skin>_<mask>.png, one sprite per neighbour mask (Tools/design/import_p3.py)
                Sprite s = SpriteSidecarPostprocessor.Load($"Tiles/{skin.ToLowerInvariant()}_{m}");
                if (s == null) s = SpriteSidecarPostprocessor.Load($"Placeholder/Tiles/{skin.ToLowerInvariant()}_{m:00}");
                result[m] = s;
            }
            return result;
        }

        // ------------------------------------------------------------------ generated backdrop textures
        static Sprite GradientSprite(string name, int h, Func<float, Color> colorAt, float ppu)
        {
            Directory.CreateDirectory(GeneratedDir);
            string path = $"{GeneratedDir}/{name}.png";
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                var col = colorAt(1f - (y + 0.5f) / h); // k = 0 at the top of the texture, 1 at the bottom
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, col);
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.TopCenter;
            ti.SetTextureSettings(st);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ level
        public class Result
        {
            public GameObject root, diver, dhow;
            public LevelData data;
            public readonly List<Oyster> oysters = new List<Oyster>();
            public readonly List<AirVent> vents = new List<AirVent>();
            public readonly List<Jellyfish> jellyfish = new List<Jellyfish>();
            public readonly List<Shark> sharks = new List<Shark>();
            public GiantClam clam;
        }

        public static LevelData LoadLevel(GameDatabase db)
        {
            if (db.levelMap == null || db.levelMeta == null) throw new Exception("level files missing from the GameDatabase; run the importer");
            return LevelData.Parse(db.levelMap.text, db.levelMeta.text);
        }

        /// <summary>Validates the map (B5) and throws when a rule fails, so no build ships a broken level.</summary>
        public static LevelValidator.Report Validate(GameDatabase db, LevelData L)
        {
            var b = db.Balance;
            var rep = LevelValidator.Validate(L, b.movement.swimSpeed, b.breath);
            Debug.Log("[LevelValidator]\n" + rep);
            if (!rep.ok) throw new Exception("sea map failed validation:\n" + rep);
            return rep;
        }

        /// <summary>
        /// The P3 background layers with the sea.meta.json parallax factors. bg_sky and bg_coast keep their world height
        /// above the waterline; bg_far, bg_mid, light_rays and fg_near cover the screen below it (P3 mockup) and are
        /// clipped to the water by a SpriteMask. Returns false when the P3 backgrounds are not imported.
        /// </summary>
        static bool BuildParallax(Transform root, LevelData L)
        {
            var skyArt = SpriteSidecarPostprocessor.Load("Backgrounds/bg_sky");
            if (skyArt == null) return false;
            var layers = new GameObject("Parallax").transform;
            layers.SetParent(root, false);
            float Factor(string id, float dflt) { foreach (var e in L.parallax) if (e.layer == id) return e.factor; return dflt; }

            // the water below y = 0: the mask the underwater layers draw inside
            var maskGo = new GameObject("WaterMask");
            maskGo.transform.SetParent(layers, false);
            var mask = maskGo.AddComponent<SpriteMask>();
            mask.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GeneratedDir + "/sea_gradient.png");
            var mb = mask.sprite != null ? mask.sprite.bounds.size : Vector3.one;
            float maskW = LevelData.Cols + 200f, maskH = LevelData.Rows + 40f;
            maskGo.transform.localScale = new Vector3(maskW / mb.x, maskH / mb.y, 1f);
            maskGo.transform.localPosition = new Vector3(LevelData.Cols * 0.5f, 0f, 0f); // the gradient's pivot is top centre

            SpriteRenderer Layer(string id, string sorting, int order, bool screenY, float worldY, bool masked, float fadeTo = 0f, float alpha = 1f, float sway = 0f)
            {
                var art = SpriteSidecarPostprocessor.Load("Backgrounds/" + id);
                if (art == null) return null;
                var sr = Sprite(layers, id, art, sorting, order);
                float w = art.bounds.size.x;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(w * 3f, art.bounds.size.y);
                sr.color = new Color(1f, 1f, 1f, alpha);
                if (masked) sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                var pl = sr.gameObject.AddComponent<ParallaxLayer>();
                pl.factor = Factor(id, 0f);
                pl.tileWidth = w;
                pl.lockToScreenY = screenY;
                pl.worldY = worldY;
                pl.fadeToY = fadeTo;
                pl.baseAlpha = alpha;
                pl.sway = sway;
                sr.transform.localPosition = new Vector3(LevelData.Cols * 0.5f, worldY, 0f);
                return sr;
            }

            // sky: bottom on the waterline; coast: its base sits on the horizon (the waterline)
            Layer("bg_sky", "SkyFar", 0, false, skyArt.bounds.size.y * 0.5f - 0.2f, false);
            var coast = SpriteSidecarPostprocessor.Load("Backgrounds/bg_coast");
            if (coast != null) Layer("bg_coast", "SkyFar", 1, false, coast.bounds.size.y * 0.5f - 0.05f, false);
            Layer("bg_far", "ParallaxFar", 0, true, 0f, true);
            Layer("bg_mid", "ParallaxMid", 0, true, 0f, true);
            // light rays: about 25 %, Shallows and Middle only (fade out by the top of the Deep)
            Layer("light_rays", "ParallaxMid", 5, true, 0f, true, -25f, 0.25f, 0.6f);
            Layer("fg_near", "Foreground", 0, true, 0f, true);
            return true;
        }

        public static Result Build(GameDatabase db, Prefabs p)
        {
            var L = LoadLevel(db);
            Validate(db, L);
            var b = db.Balance;
            var r = new Result { data = L, root = new GameObject("Level") };
            var root = r.root.transform;

            // backdrop: sky above the surface, the underwater gradient below (B2 stops), DepthTint over the seabed
            float width = LevelData.Cols + 2f * 20f;
            var skySprite = GradientSprite("sky_gradient", 128, k => Color.Lerp(Palette.SkyTop, Palette.SkyHorizon, k), 128f / 8f);
            var sky = Sprite(root, "Sky", skySprite, "Sky", 0, new Vector3(LevelData.Cols * 0.5f, 8f, 0f));
            sky.transform.localScale = new Vector3(width / (4f / (128f / 8f)), 1f, 1f);
            var seaSprite = GradientSprite("sea_gradient", 256, k => Palette.SeaAtDepth(k * (LevelData.Rows + Border) * b.zones.metresPerUnit), 256f / (LevelData.Rows + Border));
            var sea = Sprite(root, "UnderwaterGradient", seaSprite, "Sky", 1, new Vector3(LevelData.Cols * 0.5f, 0f, 0f));
            sea.transform.localScale = new Vector3(width / (4f / (256f / (LevelData.Rows + Border))), 1f, 1f);
            var tintSprite = GradientSprite("depth_tint", 128, k => new Color(Palette.Sea80.r, Palette.Sea80.g, Palette.Sea80.b, Mathf.Lerp(0f, 0.45f, k)), 128f / LevelData.Rows);
            var tint = Sprite(root, "DepthTint", tintSprite, "DepthTint", 0, new Vector3(LevelData.Cols * 0.5f, 0f, 0f));
            tint.transform.localScale = new Vector3(width / (4f / (128f / LevelData.Rows)), 1f, 1f);
            var surfArt = Art("Backgrounds", "water_surface", "water_surface_placeholder");
            var surf = Sprite(root, "WaterSurface", surfArt, "WaterSurface", 0, new Vector3(LevelData.Cols * 0.5f, 0f, 0f));
            surf.drawMode = SpriteDrawMode.Tiled;
            surf.size = new Vector2(width, surfArt != null ? surfArt.bounds.size.y : 0.2f);
            if (!BuildParallax(root, L))
            {
                var sun = Sprite(root, "Sun", Art("Pickups", null, "pickup_glow"), "SkyFar", 0, new Vector3(44f, 4.2f, 0f));
                sun.color = Palette.Sun;
                sun.transform.localScale = Vector3.one * 2.4f;
            }

            // seabed tilemap: sand in rows 0–24, rock below, a solid border round the map
            var sand = BuildRuleTile("Sand");
            var rock = BuildRuleTile("Rock");
            var grid = new GameObject("Grid", typeof(Grid));
            grid.transform.SetParent(root, false);
            var tmGo = new GameObject("Seabed", typeof(Tilemap), typeof(TilemapRenderer));
            tmGo.transform.SetParent(grid.transform, false);
            tmGo.layer = Bootstrap.LayerSeabed;
            var tm = tmGo.GetComponent<Tilemap>();
            var tr = tmGo.GetComponent<TilemapRenderer>();
            tr.sortingLayerName = "Level";
            tr.mode = TilemapRenderer.Mode.Chunk;
            if (Unlit != null) tr.sharedMaterial = Unlit;
            int sandRows = Mathf.RoundToInt(b.zones.middleMaxDepth / b.zones.metresPerUnit); // rows 0–24
            for (int row = 0; row < LevelData.Rows + Border; row++)
                for (int col = -Border; col < LevelData.Cols + Border; col++)
                {
                    bool solid = row >= LevelData.Rows || col < 0 || col >= LevelData.Cols || L.IsSolid(col, row);
                    if (solid) tm.SetTile(new Vector3Int(col, -row - 1, 0), row < sandRows ? (TileBase)sand : rock);
                }
            tm.RefreshAllTiles();
            var trb = tmGo.AddComponent<Rigidbody2D>();
            trb.bodyType = RigidbodyType2D.Static;
            var tcol = tmGo.AddComponent<TilemapCollider2D>();
            tcol.compositeOperation = Collider2D.CompositeOperation.Merge;
            var comp = tmGo.AddComponent<CompositeCollider2D>();
            comp.geometryType = CompositeCollider2D.GeometryType.Polygons;

            // objects from the map characters
            var objects = new GameObject("Objects").transform;
            objects.SetParent(root, false);
            var decor = new GameObject("Decor").transform;
            decor.SetParent(root, false);
            for (int row = 0; row < LevelData.Rows; row++)
                for (int col = 0; col < LevelData.Cols; col++)
                {
                    char ch = L.At(col, row);
                    Vector2 ground = LevelData.TileGround(col, row), center = LevelData.TileCenter(col, row);
                    switch (ch)
                    {
                        case 'o': r.oysters.Add(Place(p.oyster, objects, ground, $"Oyster_{col}_{row}").GetComponent<Oyster>()); break;
                        case 'v': r.vents.Add(Place(p.vent, objects, ground, $"AirVent_{col}_{row}").GetComponent<AirVent>()); break;
                        case 'D': r.clam = Place(p.clam, objects, ground, "GiantClam").GetComponent<GiantClam>(); break;
                        case 'w': Place(p.seaweed[Hash(col, row) % p.seaweed.Length], decor, ground, $"Seaweed_{col}_{row}"); break;
                        case 'c': Place(p.coral[Hash(col, row) % p.coral.Length], decor, ground, $"Coral_{col}_{row}"); break;
                        case 'f': Place(p.fish[Hash(col, row) % p.fish.Length], decor, center, $"Fish_{col}_{row}"); break;
                    }
                }
            // P3 seabed caps on the top of sand tiles with open water above (seagrass and ripples, no collision),
            // and a few small props on open floors that the map leaves empty
            var caps = new List<Sprite>();
            for (int k = 1; k <= 4; k++) { var cs = SpriteSidecarPostprocessor.Load("Tiles/cap_" + k); if (cs != null) caps.Add(cs); }
            var capRoot = new GameObject("SeabedCaps").transform;
            capRoot.SetParent(root, false);
            int capCount = 0, scatterCount = 0;
            for (int row = 1; row < LevelData.Rows; row++)
                for (int col = 0; col < LevelData.Cols; col++)
                {
                    if (!L.IsSolid(col, row) || L.IsSolid(col, row - 1)) continue;
                    int h = Hash(col, row);
                    var top = new Vector3(col + 0.5f, -row, 0f);
                    if (row < sandRows && caps.Count > 0)
                    {
                        Sprite(capRoot, $"Cap_{col}_{row}", caps[h % caps.Count], "Level", 1, top);
                        capCount++;
                    }
                    if (p.scatter.Length > 0 && L.At(col, row - 1) == '.' && h % 7 == 0)
                    {
                        var go = Place(p.scatter[(h / 7) % p.scatter.Length], decor, top, $"Scatter_{col}_{row}");
                        if ((h & 1) == 1) go.transform.localScale = new Vector3(-1f, 1f, 1f);
                        scatterCount++;
                    }
                }
            Debug.Log($"[LevelBuilder] {capCount} seabed caps, {scatterCount} scattered props");

            foreach (var jd in L.jellyfish)
            {
                Vector2 c = LevelData.TileCenter(jd.tile.x, jd.tile.y);
                var j = Place(p.jellyfish, objects, c, $"Jellyfish_{jd.tile.x}_{jd.tile.y}").GetComponent<Jellyfish>();
                j.home = c;
                j.driftOverride = float.IsNaN(jd.driftX) ? -1f : jd.driftX;
                r.jellyfish.Add(j);
            }
            foreach (var sd in L.sharks)
            {
                Vector2 c = LevelData.TileCenter(sd.tile.x, sd.tile.y);
                var s = Place(p.shark, objects, c, $"Shark_{sd.tile.x}_{sd.tile.y}").GetComponent<Shark>();
                s.waypoints.Clear();
                foreach (var w in sd.waypoints) s.waypoints.Add(LevelData.TileCenter(w.x, w.y));
                r.sharks.Add(s);
            }
            r.dhow = Place(p.dhow, root, new Vector2(L.boatX, 0f), "Dhow");
            r.diver = Place(p.diver, null, new Vector2(L.ladderX, 0f), "Diver");
            return r;
        }
    }
}
