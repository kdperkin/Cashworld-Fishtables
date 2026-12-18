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
        [SerializeField] private float minSpawnInterval = 0.15f;
        [SerializeField] private float maxSpawnInterval = 0.5f;
        [SerializeField] private int maxSimultaneousFish = 70;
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
        /// Moves a level boss's route so it starts with its nose just past the screen edge and leaves just past
        /// the other edge, and sets its speed so the crossing takes about bossCrossSeconds.
        /// </summary>
        private void RouteBossOnScreen(GameObject go, Vector3[] path)
        {
            var cam = Camera.main;
            var mover = go.GetComponent<FishPathMovement>();
            if (cam == null || cam.orthographic || mover == null || path == null || path.Length < 2) return;
            var rs = go.GetComponentsInChildren<Renderer>();
            bool any = false; Bounds b = default;
            foreach (var r in rs)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            float halfBody = any ? Mathf.Max(b.extents.x, b.extents.z) : 6f;
            float z = path[path.Length / 2].z;
            float dist = Mathf.Max(1f, z - cam.transform.position.z);
            float halfView = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            float edge = halfView + halfBody * 0.7f;   // most of the body off screen, the head peeking in
            bool leftToRight = path[path.Length - 1].x > path[0].x;
            float startX = cam.transform.position.x + (leftToRight ? -edge : edge);
            float endX = cam.transform.position.x + (leftToRight ? edge : -edge);
            float oldStart = path[0].x, oldEnd = path[path.Length - 1].x;
            var p = new Vector3[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                float t = Mathf.Approximately(oldEnd, oldStart) ? i / (float)(path.Length - 1) : (path[i].x - oldStart) / (oldEnd - oldStart);
                p[i] = new Vector3(Mathf.Lerp(startX, endX, t), path[i].y, path[i].z);
            }
            go.transform.position = p[0];
            float length = 0f;
            for (int i = 1; i < p.Length; i++) length += Vector3.Distance(p[i - 1], p[i]);
            mover.InitializePath(p, length / Mathf.Max(4f, bossCrossSeconds));
            mover.AttackLunge = true;
        }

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
                yield return new WaitForSeconds(Random.Range(minSpawnInterval, maxSpawnInterval));
                if (FishCreature.Active.Count >= maxSimultaneousFish) continue;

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
                total += d.Weight;
            }
            if (options.Count == 0) return (default, null);

            float r = Random.Range(0f, total);
            foreach (var o in options)
            {
                r -= o.Item2.Weight;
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
            if (d.Id == "CosmicSpaceship") return FlyPath(d);
            if (d.Id == "SpaceFlamingo") return StrutPath(d);

            bool big = d.IsBoss || d.Tier == CharacterTier.Large;
            float pad = big ? 8f : 4f;
            int style = big ? Random.Range(0, 2) : Random.Range(0, 5);
            if (style >= 3) return PatternPath(style == 3);
            // Start and end at different depths so characters drift toward and away from the camera
            float z0 = Random.Range(zMin, zMax), z1 = Random.Range(zMin, zMax);
            if (big) { z0 = Mathf.Max(z0, 0f); z1 = Mathf.Max(z1, 0f); } // bosses stay back so they don't fill the screen
            float startX, endX, startY, endY, midY1, midY2;

            if (style == 0 || style == 1)
            {
                bool leftToRight = style == 0;
                startX = leftToRight ? xMin - pad : xMax + pad;
                endX = leftToRight ? xMax + pad : xMin - pad;
                float lo = big ? yMin + 2f : yMin, hi = big ? yMax - 2f : yMax;
                startY = Random.Range(lo, hi);
                endY = Random.Range(lo, hi);
                midY1 = startY + Random.Range(-3f, 3f);
                midY2 = endY + Random.Range(-3f, 3f);
            }
            else
            {
                bool fromLeft = Random.value > 0.5f;
                startX = fromLeft ? xMin - pad : xMax + pad;
                endX = fromLeft ? xMax + pad : xMin - pad;
                startY = yMax + 3f;
                endY = Random.Range(yMin, yMax * 0.5f);
                midY1 = (startY + endY) * 0.6f;
                midY2 = (startY + endY) * 0.3f;
            }

            midY1 = Mathf.Clamp(midY1, yMin - 1f, yMax + 2f);
            midY2 = Mathf.Clamp(midY2, yMin - 1f, yMax + 2f);

            float zMid = (z0 + z1) * 0.5f + Random.Range(-1.5f, 1.5f);
            return new[]
            {
                new Vector3(startX, startY, z0),
                new Vector3(Mathf.Lerp(startX, endX, 0.25f), midY1, Mathf.Lerp(z0, zMid, 0.5f)),
                new Vector3(Mathf.Lerp(startX, endX, 0.50f), (midY1 + midY2) * 0.5f, zMid),
                new Vector3(Mathf.Lerp(startX, endX, 0.75f), midY2, Mathf.Lerp(zMid, z1, 0.5f)),
                new Vector3(endX, endY, z1),
            };
        }

        // ---------------- Setup ----------------

        public void SetRoster(List<SpawnEntry> entries) { roster = entries; }

        /// <summary>Legacy setter used by the old scene builder.</summary>
        public void SetConfigs(List<FishSpawnConfig> configs) { fishConfigs = configs; }

        public void SpawnRandomFish() => SpawnOne(false);
    }
}
