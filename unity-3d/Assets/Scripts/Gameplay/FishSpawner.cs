using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Sends Galaxy Raid characters across the screen: schools of small fry, single swimmers,
    /// rare special crabs and bosses (with a warning banner), and Lightning / Vortex variants.
    /// </summary>
    public class FishSpawner : MonoBehaviour
    {
        [System.Serializable]
        public struct SpawnEntry
        {
            public string characterId;
            public GameObject prefab;
        }

        // Legacy config kept so the old scene builder still compiles.
        [System.Serializable]
        public struct FishSpawnConfig
        {
            public string speciesName;
            public GameObject prefab;
            public int multiplier;
            public float health;
            public float speed;
            public bool isBoss;
            public Color popupColor;
            public float spawnWeight;
        }

        [Header("Galaxy Raid roster (filled by CashWorld > Rebuild Character Prefabs)")]
        [SerializeField] private List<SpawnEntry> roster = new List<SpawnEntry>();

        [Header("Legacy")]
        [SerializeField] private List<FishSpawnConfig> fishConfigs = new List<FishSpawnConfig>();

        [Header("Spawn Rate")]
        // New field names so the old values saved in the scene (30 fish, one every 0.8-1.8s) no longer apply.
        [SerializeField] private float spawnEveryMin = 0.2f;
        [SerializeField] private float spawnEveryMax = 0.55f;
        [SerializeField] private int maxFishOnScreen = 60;
        [Tooltip("Small characters are this many times more likely to be picked.")]
        [SerializeField] private float smallBoost = 1.8f;
        [SerializeField] private int maxBosses = 2;

        [Header("Level bosses (timed, in order, then repeat)")]
        // Seconds, not minutes. New field names so old values saved in the scene (2 and 3 minutes) no longer apply.
        [Tooltip("Seconds of play before the first level boss arrives.")]
        [SerializeField] private float firstLevelBossSeconds = 10f;
        [Tooltip("Seconds between level bosses. The next one arrives on time whether or not the last one was caught.")]
        [SerializeField] private float levelBossEverySeconds = 10f;
        [Tooltip("Most level bosses on screen at once.")]
        [SerializeField] private int maxLevelBossesOnScreen = 3;
        [Tooltip("Smallest a level boss may look: its biggest side as a share of the screen.")]
        [SerializeField] private float bossMinScreenShare = 0.25f;
        [Tooltip("Largest a level boss may look, so it never fills the screen.")]
        [SerializeField] private float bossMaxScreenShare = 0.6f;
        [Tooltip("Seconds a level boss takes to cross the screen.")]
        [SerializeField] private float bossCrossSeconds = 15f;

        [Header("Astronaut (charges the SPACE BLASTER)")]
        [Tooltip("Seconds between astronauts. One is kept alive at a time; catching it fills the blaster charge.")]
        [SerializeField] private float astronautIntervalSeconds = 120f;

        [Header("Play Area Bounds")]
        [SerializeField] private float xMin = -22f;
        [SerializeField] private float xMax = 22f;
        [SerializeField] private float yMin = -5f;
        [SerializeField] private float yMax = 10f;
        [SerializeField] private float zMin = -3f;
        [SerializeField] private float zMax = 7f;

        private readonly List<(SpawnEntry entry, CharacterDef def)> _pool = new List<(SpawnEntry, CharacterDef)>();

        public static FishSpawner Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        /// <summary>
        /// Creates one fish of this character at a point, for a shot that has already won it.
        /// The caller pays it out right away.
        /// </summary>
        /// <summary>The model prefab for a character id (e.g. "Astronaut"), or null. For show pieces such as the jackpot page.</summary>
        public GameObject PrefabFor(string id)
        {
            foreach (var e in roster) if (e.characterId == id) return e.prefab;
            return null;
        }

        public FishCreature SpawnPrize(CharacterDef d, Vector3 at)
        {
            if (d == null) return null;
            // Never a second copy of a level boss: use the one on screen if it is there
            if (d.IsLevelBoss) { var alive = FindAlive(d); if (alive != null) return alive; }
            GameObject prefab = null;
            foreach (var e in roster)
            {
                if (e.characterId == d.Id) { prefab = e.prefab; break; }
            }
            if (prefab == null) return null;

            var go = Instantiate(prefab, at, Quaternion.identity, transform);
            var creature = go.GetComponent<FishCreature>();
            if (creature == null) creature = go.AddComponent<FishCreature>();
            creature.SetCharacter(d.Id);
            creature.SetVariant(FishVariant.Normal);
            return creature;
        }

        private void Start()
        {
            foreach (var e in roster)
            {
                var d = GalaxyRaidPaytable.Get(e.characterId);
                if (d != null && e.prefab != null) _pool.Add((e, d));
            }
            if (_pool.Count == 0) Debug.LogWarning("[Galaxy Raid] FishSpawner roster is empty. Run CashWorld > Rebuild Character Prefabs.");
            StartCoroutine(SpawnLoop());
            StartCoroutine(LevelBossLoop());
            StartCoroutine(AstronautLoop());
            if (GalaxyRaidFeatures.FishingGrounds) StartCoroutine(TideLoop());
            StartCoroutine(ParadeLoop());
        }

        // ---------------- Level bosses ----------------

        /// <summary>The level boss on screen right now, or null. Shots send this to the server.</summary>
        public static CharacterDef ActiveLevelBoss
        {
            get
            {
                var f = FindAliveLevelBoss();
                return f != null ? f.Def : null;
            }
        }

        public static int CountAliveLevelBosses()
        {
            int n = 0;
            foreach (var f in FishCreature.Active)
                if (f != null && !f.IsDead && f.Def != null && f.Def.IsLevelBoss) n++;
            return n;
        }

        public static FishCreature FindAliveLevelBoss()
        {
            foreach (var f in FishCreature.Active)
                if (f != null && !f.IsDead && f.Def != null && f.Def.IsLevelBoss) return f;
            return null;
        }

        /// <summary>The on-screen fish of this character, if one is alive.</summary>
        public static FishCreature FindAlive(CharacterDef d)
        {
            if (d == null) return null;
            foreach (var f in FishCreature.Active)
                if (f != null && !f.IsDead && f.Def == d) return f;
            return null;
        }

        /// <summary>The astronaut: on a timer, not random. Catching it fills the SPACE BLASTER charge.</summary>
        /// <summary>Fish tide (spec): every 60 s, 12 fish arrive one every 0.5 s. Runs only with GalaxyRaidFeatures.FishingGrounds on.</summary>
        private IEnumerator TideLoop()
        {
            var interval = new WaitForSeconds(60f);
            var step = new WaitForSeconds(0.5f);
            while (true)
            {
                yield return interval;
                for (int i = 0; i < 12; i++)
                {
                    SpawnRandomFish();
                    yield return step;
                }
            }
        }

        private IEnumerator AstronautLoop()
        {
            yield return new WaitForSeconds(astronautIntervalSeconds);
            while (true)
            {
                var pick = _pool.Find(p => p.def != null && p.def.Id == "Astronaut");
                if (pick.def != null && FindAlive(pick.def) == null)
                    Spawn(pick, Path(pick.def), false);
                yield return new WaitForSeconds(astronautIntervalSeconds);
            }
        }

        private IEnumerator LevelBossLoop()
        {
            var levels = new List<(SpawnEntry entry, CharacterDef def)>();
            foreach (var p in _pool) if (p.def.IsLevelBoss) levels.Add(p);
            levels.Sort((a, b) => a.def.Level.CompareTo(b.def.Level));
            if (levels.Count == 0) yield break;

            yield return new WaitForSeconds(firstLevelBossSeconds);
            int i = 0;
            while (true)
            {
                var pick = levels[i];
                // One level boss at a time: wait for the last one to leave or be caught before the next arrives
                while (CountAliveLevelBosses() >= maxLevelBossesOnScreen) yield return new WaitForSeconds(1f);
                var bossPath = BossPath(pick.def);
                var bossGo = Spawn(pick, bossPath, false);
                if (bossGo != null) { FitBossToScreen(bossGo); RouteBossOnScreen(bossGo, bossPath); }
                var bossMove = bossGo != null ? bossGo.GetComponent<FishPathMovement>() : null;
                if (bossMove != null) bossMove.AttackLunge = true;   // charges the screen halfway across
                bool main = pick.def.Level == levels[levels.Count - 1].def.Level;
                FishShooter.Audio.SoundManager.Instance?.PlayBossEntrance(pick.def.Name);
                RaidBanner.Warn($"LEVEL {pick.def.Level}  {pick.def.Name.ToUpper()}{(main ? "  MAIN BOSS" : "")}  LEVEL BONUS x2-x5", main ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.75f, 0.2f));
                i = (i + 1) % levels.Count;
                yield return new WaitForSeconds(levelBossEverySeconds);
            }
        }

        /// <summary>
        /// Gives a level boss a route from a random angle (side, corner or diagonal): it enters with its head just
        /// past the screen edge, crosses, and leaves past the far edge in about bossCrossSeconds.
        /// Crab bosses keep walking along the bottom, from either side.
        /// </summary>
        private void RouteBossOnScreen(GameObject go, Vector3[] path)
        {
            var mover = go.GetComponent<FishPathMovement>();
            if (mover == null || path == null || path.Length < 2) return;
            var fc = go.GetComponent<FishCreature>();
            var rs = go.GetComponentsInChildren<Renderer>();
            bool any = false; Bounds b = default;
            foreach (var r in rs)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            float halfBody = any ? Mathf.Max(b.extents.x, b.extents.y) : 6f;
            float z = path[path.Length / 2].z;
            Vector3[] p;
            bool crawl = fc != null && fc.Def != null && fc.Def.Motion == SwimStyle.Crawl;
            if (crawl)
            {
                // crabs: along the floor, entering right at the edge
                ViewAt(z, out float cx, out float cy, out float hw, out float hh);
                float edge = hw + halfBody * 0.7f;
                bool lr = Random.value > 0.5f;
                p = new Vector3[path.Length];
                for (int i = 0; i < path.Length; i++)
                {
                    float t = i / (float)(path.Length - 1);
                    p[i] = new Vector3(cx + Mathf.Lerp(lr ? -edge : edge, lr ? edge : -edge, t), path[i].y, path[i].z);
                }
            }
            else p = EdgeRoute(z, halfBody * 0.7f, 1.6f, 6, 62f, 0.35f);
            go.transform.position = p[0];
            float length = 0f;
            for (int i = 1; i < p.Length; i++) length += Vector3.Distance(p[i - 1], p[i]);
            mover.InitializePath(p, length / Mathf.Max(4f, bossCrossSeconds));
            mover.AttackLunge = true;
        }

        // ---------------- Routes from every direction ----------------

        /// <summary>The visible area at depth z: centre and half width / half height in world units.</summary>
        private void ViewAt(float z, out float cx, out float cy, out float hw, out float hh)
        {
            var cam = Camera.main;
            if (cam == null || cam.orthographic)
            {
                cx = (xMin + xMax) * 0.5f; cy = (yMin + yMax) * 0.5f; hw = (xMax - xMin) * 0.5f; hh = (yMax - yMin) * 0.5f;
                return;
            }
            float dist = Mathf.Max(1f, z - cam.transform.position.z);
            hh = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            hw = hh * cam.aspect;
            cx = cam.transform.position.x; cy = cam.transform.position.y;
        }

        // distance from p (relative to the centre) along d to the edge of a box of half size hw x hh
        private static float ExitT(Vector2 p, Vector2 d, float hw, float hh)
        {
            float tx = Mathf.Abs(d.x) > 1e-4f ? ((d.x > 0f ? hw : -hw) - p.x) / d.x : float.MaxValue;
            float ty = Mathf.Abs(d.y) > 1e-4f ? ((d.y > 0f ? hh : -hh) - p.y) / d.y : float.MaxValue;
            return Mathf.Max(0f, Mathf.Min(tx, ty));
        }

        /// <summary>
        /// A route that enters from a random direction (any side, corner or diagonal) and leaves on the far side.
        /// pad = how far past the edge it starts and ends; wiggle = sideways curve size; maxAngle = steepest travel
        /// (degrees from level, so nothing swims straight up or down); spread = how far off-centre the line can pass.
        /// </summary>
        private Vector3[] EdgeRoute(float z, float pad, float wiggle, int n, float maxAngle = 75f, float spread = 0.65f)
        {
            ViewAt(z, out float cx, out float cy, out float hw, out float hh);
            // travel angle: a third level-ish, a third diagonal, a third steep (from the top or bottom)
            float r = Random.value;
            float ang = r < 0.33f ? Random.Range(-22f, 22f) : r < 0.66f ? Random.Range(25f, 50f) * (Random.value > 0.5f ? 1f : -1f)
                                    : Random.Range(50f, maxAngle) * (Random.value > 0.5f ? 1f : -1f);
            ang = Mathf.Clamp(ang, -maxAngle, maxAngle);
            if (Random.value > 0.5f) ang += 180f;   // either way across
            Vector2 d = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            Vector2 perp = new Vector2(-d.y, d.x);
            Vector2 mid = perp * Random.Range(-spread, spread) * Mathf.Min(hw, hh);
            float bw = hw + pad, bh = hh + pad;
            Vector2 a = mid - d * ExitT(mid, -d, bw, bh);
            Vector2 e = mid + d * ExitT(mid, d, bw, bh);
            float freq = Random.Range(0.6f, 1.6f), phase = Random.Range(0f, Mathf.PI * 2f);
            float zEnd = Mathf.Clamp(z + Random.Range(-2f, 2f), zMin, zMax + 2f);
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Vector2 q = Vector2.Lerp(a, e, t);
                float ends = Mathf.Sin(t * Mathf.PI);   // no wiggle at the entry and exit points
                q += perp * Mathf.Sin(t * Mathf.PI * 2f * freq + phase) * wiggle * ends;
                pts[i] = new Vector3(cx + q.x, cy + q.y, Mathf.Lerp(z, zEnd, t));
            }
            return pts;
        }

        /// <summary>Adds a loop-the-loop in the middle of a route (small characters only).</summary>
        private static Vector3[] AddLoop(Vector3[] pts, float radius)
        {
            int m = pts.Length / 2;
            Vector3 c = pts[m];
            Vector3 dir = (pts[m + 1] - pts[m - 1]); dir.z = 0f; dir.Normalize();
            Vector3 up = new Vector3(-dir.y, dir.x, 0f);
            if (Random.value > 0.5f) up = -up;
            var list = new List<Vector3>(pts.Length + 4);
            for (int i = 0; i < m; i++) list.Add(pts[i]);
            list.Add(c);
            list.Add(c + dir * radius + up * radius);
            list.Add(c + up * radius * 2f);
            list.Add(c - dir * radius + up * radius);
            list.Add(c + dir * radius * 0.3f);
            for (int i = m + 1; i < pts.Length; i++) list.Add(pts[i]);
            return list.ToArray();
        }

        private float WeightOf(CharacterDef d) => d.Weight * (d.Tier == CharacterTier.Small ? smallBoost : 1f);

        /// <summary>Scales a level boss so its biggest side is between a quarter and 60% of the screen at the depth it swims.</summary>
        private void FitBossToScreen(GameObject go)
        {
            var cam = Camera.main;
            if (cam == null || cam.orthographic) return;
            var rs = go.GetComponentsInChildren<Renderer>();
            bool any = false; Bounds b = default;
            foreach (var r in rs)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            float dist = Mathf.Max(1f, Vector3.Dot(b.center - cam.transform.position, cam.transform.forward));
            float viewH = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float viewW = viewH * cam.aspect;
            float share = Mathf.Max(b.size.x / viewW, b.size.y / viewH);
            if (share <= 0.0001f) return;
            float target = Mathf.Clamp(share, bossMinScreenShare, bossMaxScreenShare);
            if (Mathf.Abs(target - share) < 0.01f) return;
            go.transform.localScale *= target / share;
            var fc = go.GetComponent<FishCreature>();
            if (fc != null) fc.RebaseScale();
        }

        /// <summary>A slow, wide crossing for a level boss: enters off one side, drifts gently, leaves off the other.</summary>
        private Vector3[] BossPath(CharacterDef d)
        {
            bool leftToRight = Random.value > 0.5f;
            float pad = d.Size + 4f;
            float startX = leftToRight ? xMin - pad : xMax + pad, endX = leftToRight ? xMax + pad : xMin - pad;
            if (d.Motion == SwimStyle.Crawl)
            {
                // Crabs crawl along the bottom of the screen
                float floor = yMin + d.Size * 0.3f, zc = Mathf.Max(zMax - 2f, 2f);
                return new[]
                {
                    new Vector3(startX, floor, zc),
                    new Vector3(Mathf.Lerp(startX, endX, 0.25f), floor + 0.3f, zc),
                    new Vector3(Mathf.Lerp(startX, endX, 0.50f), floor, zc),
                    new Vector3(Mathf.Lerp(startX, endX, 0.75f), floor + 0.3f, zc),
                    new Vector3(endX, floor, zc),
                };
            }
            float mid = (yMin + yMax) * 0.5f;
            float y0 = mid + Random.Range(-1.5f, 1.5f), y1 = mid + Random.Range(-1.5f, 1.5f);
            float z = Mathf.Max(zMax - 1f, 2f);   // stays toward the back so the big body doesn't cover the screen
            return new[]
            {
                new Vector3(startX, y0, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.25f), y0 + 1.2f, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.50f), (y0 + y1) * 0.5f - 1.0f, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.75f), y1 + 1.0f, z),
                new Vector3(endX, y1, z),
            };
        }

        private IEnumerator SpawnLoop()
        {
            for (int i = 0; i < 10; i++) SpawnOne(smallOnly: true);

            while (true)
            {
                yield return new WaitForSeconds(Random.Range(spawnEveryMin, spawnEveryMax));
                if (FishCreature.Active.Count >= maxFishOnScreen) continue;

                var pick = Pick();
                if (pick.def == null) continue;

                if (pick.def.Tier == CharacterTier.Small && Random.value < 0.7f) StartCoroutine(School(pick));
                else Spawn(pick, Path(pick.def), true);
            }
        }

        private void SpawnOne(bool smallOnly)
        {
            var pick = Pick(smallOnly);
            if (pick.def != null) Spawn(pick, Path(pick.def), false);
        }

        private IEnumerator School((SpawnEntry entry, CharacterDef def) pick)
        {
            Vector3[] basePath = Path(pick.def);
            // single file: every fish follows the same curved route, one after another, with a gentle S-wave
            int count = Random.Range(6, 11);
            float phase = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3[basePath.Length];
                // each school member gets its own wave size, rhythm and timing, so the batch never moves in lockstep
                float amp = Random.Range(0.6f, 1.8f), freq = Random.Range(0.35f, 0.6f), own = phase + Random.Range(-0.6f, 0.6f);
                for (int k = 0; k < p.Length; k++)
                {
                    float wave = Mathf.Sin(k * freq + own) * amp;
                    p[k] = basePath[k] + new Vector3(0f, wave, 0f);
                }
                Spawn(pick, p, false);
                yield return new WaitForSeconds(Random.Range(0.22f, 0.3f));
            }
        }

        private (SpawnEntry entry, CharacterDef def) Pick(bool smallOnly = false)
        {
            int bosses = 0;
            var specialsAlive = new HashSet<string>();
            foreach (var f in FishCreature.Active)
            {
                if (f == null || f.Def == null) continue;
                if (f.Def.IsBoss && !f.Def.IsLevelBoss) bosses++;
                if (f.Def.IsSpecial) specialsAlive.Add(f.Def.Id);
            }

            float total = 0f;
            var options = new List<(SpawnEntry, CharacterDef)>();
            foreach (var p in _pool)
            {
                var d = p.def;
                if (d.IsLevelBoss) continue;   // level bosses only come from the level timer
                if (smallOnly && d.Tier != CharacterTier.Small) continue;
                if (d.IsBoss && bosses >= maxBosses) continue;
                if (d.IsSpecial && specialsAlive.Contains(d.Id)) continue; // one of each special at a time
                options.Add(p);
                total += WeightOf(d);
            }
            if (options.Count == 0) return (default, null);

            float r = Random.Range(0f, total);
            foreach (var o in options)
            {
                r -= WeightOf(o.Item2);
                if (r <= 0f) return o;
            }
            return options[options.Count - 1];
        }

        private GameObject Spawn((SpawnEntry entry, CharacterDef def) pick, Vector3[] path, bool announce)
        {
            var d = pick.def;
            var go = Instantiate(pick.entry.prefab, path[0], Quaternion.identity, transform);

            var creature = go.GetComponent<FishCreature>();
            if (creature == null) creature = go.AddComponent<FishCreature>();
            creature.SetCharacter(d.Id);

            var variant = FishVariant.Normal;
            if (d.Lightning && Random.value < GalaxyRaidRules.LightningVariantChance) variant = FishVariant.Lightning;
            else if (d.Vortex && Random.value < GalaxyRaidRules.VortexVariantChance) variant = FishVariant.Vortex;
            creature.SetVariant(variant);

            var mover = go.GetComponent<FishPathMovement>();
            if (mover == null) mover = go.AddComponent<FishPathMovement>();
            // level bosses cross more slowly, like the bosses in the reference video
            // every fish swims at its own pace; bosses are always the slowest on screen
            float bossSlow = d.IsBoss ? 0.45f : 1f;
            mover.InitializePath(path, d.Speed * Random.Range(0.6f, 1.4f) * bossSlow);
            mover.Wander = d.IsBoss ? 0f : d.Tier == CharacterTier.Small ? Random.Range(0.7f, 1.3f) : d.Tier == CharacterTier.Medium ? Random.Range(0.3f, 0.6f) : 0f;

            if (announce && d.IsBoss)
            {
                string label = d.PowerUp ? "  POWER UP" : "";
                FishShooter.Audio.SoundManager.Instance?.PlayBossEntrance(d.Name);
                RaidBanner.Warn($"WARNING  {d.Name.ToUpper()} APPROACHING{label}", new Color(1f, 0.35f, 0.3f));
            }
            return go;
        }

        // Spaceship: a straight, level flight across the screen (no bobbing, so it doesn't look like it floats)
        private Vector3[] FlyPath(CharacterDef d)
        {
            bool lr = Random.value > 0.5f;
            float pad = d.Size + 4f;
            float startX = lr ? xMin - pad : xMax + pad, endX = lr ? xMax + pad : xMin - pad;
            float y = Random.Range(yMin + 1f, yMax - 1f), z = Mathf.Max(zMax - 1f, 2f);
            return new[]
            {
                new Vector3(startX, y, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.25f), y, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.50f), y, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.75f), y, z),
                new Vector3(endX, y, z),
            };
        }

        // Flamingo: a low strutting walk across the screen, with a small hop on each step
        private Vector3[] StrutPath(CharacterDef d)
        {
            bool lr = Random.value > 0.5f;
            float pad = d.Size + 4f;
            float startX = lr ? xMin - pad : xMax + pad, endX = lr ? xMax + pad : xMin - pad;
            float low = yMin + 1.5f, z = Random.Range(zMin, zMax);
            return new[]
            {
                new Vector3(startX, low, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.25f), low + 0.9f, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.50f), low, z),
                new Vector3(Mathf.Lerp(startX, endX, 0.75f), low + 0.9f, z),
                new Vector3(endX, low, z),
            };
        }

        // Small fish: wavy or zigzag routes across the screen
        private Vector3[] PatternPath(bool wave)
        {
            bool lr = Random.value > 0.5f;
            float pad = 4f;
            float startX = lr ? xMin - pad : xMax + pad, endX = lr ? xMax + pad : xMin - pad;
            float mid = Random.Range(yMin + 2.5f, yMax - 2.5f), z = Random.Range(zMin, zMax);
            var pts = new Vector3[5];
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                float y = wave ? mid + Mathf.Sin(t * Mathf.PI * 3f) * 2.5f : mid + (i % 2 == 0 ? 2.5f : -2.5f);
                pts[i] = new Vector3(Mathf.Lerp(startX, endX, t), y, z);
            }
            return pts;
        }

        private Vector3[] Path(CharacterDef d)
        {
            if (d.Id == "SpaceFlamingo") return StrutPath(d);
            bool big = d.IsBoss || d.Tier == CharacterTier.Large;
            if (d.Motion == SwimStyle.Crawl && !big) return StrutPath(d);   // little crabs keep walking the floor
            float z = Random.Range(zMin, zMax);
            if (big) z = Mathf.Max(z, 0f);   // big ones stay back so they don't fill the screen
            if (d.Id == "CosmicSpaceship") return EdgeRoute(z, d.Size + 2f, 0f, 5, 35f);   // ships fly straight
            if (big) return EdgeRoute(z, d.Size * 0.8f + 2f, Random.Range(0.8f, 2.2f), 6, 60f);
            // small and medium: curvy, chaotic routes from any side; some loop the loop
            bool small = d.Tier == CharacterTier.Small;
            var pts = EdgeRoute(z, d.Size + 2f, small ? Random.Range(1.5f, 4f) : Random.Range(1f, 2.5f), small ? 8 : 6, 72f);
            if (small && Random.value < 0.3f) pts = AddLoop(pts, Random.Range(1.6f, 3f));
            return pts;
        }

        // ---------------- Setup ----------------

        public void SetRoster(List<SpawnEntry> entries) { roster = entries; }

        /// <summary>Legacy setter used by the old scene builder.</summary>
        public void SetConfigs(List<FishSpawnConfig> configs) { fishConfigs = configs; }

        public void SpawnRandomFish() => SpawnOne(false);

        /// <summary>Spawns one character by id (visual; editor tests and the summon card).</summary>
        public bool SpawnById(string id)
        {
            for (int i = 0; i < 400; i++)
            {
                var pick = Pick();
                if (pick.def != null && pick.def.Id == id) { Spawn(pick, Path(pick.def), pick.def.IsBoss); return true; }
            }
            return false;
        }

        /// <summary>Calls one boss in (summon card). Visual spawn only; what a shot wins is decided as usual.</summary>
        public void SpawnBoss()
        {
            for (int i = 0; i < 40; i++)
            {
                var pick = Pick();
                if (pick.def != null && pick.def.IsBoss && !pick.def.IsLevelBoss) { Spawn(pick, Path(pick.def), true); return; }
            }
        }

        // Big crossers: every so often a large or boss character sweeps across, so the screen always has a showpiece.
        private IEnumerator ParadeLoop()
        {
            yield return new WaitForSeconds(20f);
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(25f, 40f));
                if (FishCreature.Active.Count >= maxFishOnScreen + 10) continue;
                for (int i = 0; i < 40; i++)
                {
                    var pick = Pick();
                    if (pick.def != null && pick.def.Tier == CharacterTier.Large) { Spawn(pick, Path(pick.def), false); break; }
                }
            }
        }
    }
}
