using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Every special attack in Galaxy Raid (matching the manual's mini games, re-themed):
    ///   Supernova Bomb Crab  -> chained bomb explosions over a wide area      (manual: Super Bomb Crab)
    ///   Laser Crab           -> one laser shot within a time limit            (manual: Laser Crab)
    ///   Drill Crab           -> bouncing drill that self-explodes             (manual: Drill Crab / Breaking Drill)
    ///   Jackpot Roulette Crab-> golden roulette, tap to stop, max x800        (manual: Roulette Crab)
    ///   Lightning variants   -> lightning chain catches fish until it runs out (manual: Lightning Chain)
    ///   Vortex variants      -> pulls every fish of the same kind into a whirlpool (manual: Vortex Fish)
    ///   Thunder Nebula Dragon-> dragons strike every fish on screen, x1..x3   (manual: Thunder Dragon)
    ///   Power Up bosses      -> Awaken Attack multiplier                      (manual: POWER UP)
    ///   Rockets              -> random rockets while shooting                 (manual: Rocket)
    /// </summary>
    public class SpecialAttacks : MonoBehaviour
    {
        private static SpecialAttacks _host;

        public static int LaserBet { get; private set; }
        public static bool LaserArmed => LaserBet > 0;
        private static float _laserDeadline;

        private static SpecialAttacks Host
        {
            get
            {
                if (_host == null) _host = new GameObject("SpecialAttacks").AddComponent<SpecialAttacks>();
                return _host;
            }
        }

        private static readonly Color Gold = new Color(1f, 0.82f, 0.2f);

        // ---------------- Entry point ----------------

        public static void Trigger(FishCreature fish, int bet)
        {
            if (fish == null || fish.Def == null) return;
            Vector3 pos = fish.transform.position;
            switch (fish.Def.Special)
            {
                case SpecialKind.SupernovaBomb:   Host.StartCoroutine(Host.SupernovaBomb(pos, bet)); break;
                case SpecialKind.LaserBeam:       ArmLaser(bet); break;
                case SpecialKind.BreakingDrill:   Host.StartCoroutine(Host.BreakingDrill(pos, bet)); break;
                case SpecialKind.JackpotRoulette: JackpotRouletteUI.Run(bet, w => GameManager.Instance?.AddWinnings(w, null)); break;
                case SpecialKind.ThunderDragon:   Host.StartCoroutine(Host.ThunderDragon(pos, bet)); break;
            }

            if (fish.Variant == FishVariant.Lightning) Host.StartCoroutine(Host.LightningChain(pos, bet));
            else if (fish.Variant == FishVariant.Vortex) Host.StartCoroutine(Host.Vortex(pos, fish.Def.Id, bet));
        }

        // ---------------- Capture helpers ----------------

        /// <summary>Distances are measured on screen (x/y), so characters swimming nearer or farther still count.</summary>
        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.y);

        private static long CaptureIn(Vector3 center, float radius, int bet, float pNormal, float pBoss, HashSet<FishCreature> skip = null, int multiplier = 1)
        {
            long total = 0;
            foreach (var f in GalaxyFx.AliveOnScreen())
            {
                if (skip != null && skip.Contains(f)) continue;
                if (Flat(f.transform.position - center).sqrMagnitude > radius * radius) continue;
                skip?.Add(f);
                if (Random.value < (f.IsBoss ? pBoss : pNormal)) total += f.Capture(bet, CaptureSource.Effect, multiplier);
            }
            return total;
        }

        // ---------------- Supernova Bomb ----------------

        private IEnumerator SupernovaBomb(Vector3 pos, int bet)
        {
            RaidBanner.Show("SUPERNOVA BOMB!", new Color(1f, 0.55f, 0.1f));
            WinBanner.Show("Catch_All", 2.2f);
            FishShooter.Audio.SoundManager.Instance?.PlayImported("Space/Cosmic_Storm", 1f);
            long total = 0;
            var tried = new HashSet<FishCreature>();
            GalaxyFx.Flash(pos, 7.5f, new Color(1f, 0.5f, 0.1f), 0.7f, 6f);
            GalaxyFx.Shake(0.5f, 0.6f);
            total += CaptureIn(pos, 7.5f, bet, 0.85f, 0.15f, tried);

            // Chained secondary blasts
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(0.3f);
                var targets = GalaxyFx.AliveOnScreen();
                if (targets.Count == 0) break;
                Vector3 p = targets[Random.Range(0, targets.Count)].transform.position;
                GalaxyFx.Flash(p, 5f, new Color(1f, 0.65f, 0.2f), 0.55f, 5f);
                GalaxyFx.Shake(0.3f, 0.3f);
                total += CaptureIn(p, 5f, bet, 0.8f, 0.12f, tried);
            }
            yield return new WaitForSeconds(0.4f);
            RaidBanner.ShowWin("SUPERNOVA BOMB", total, Gold);
        }

        // ---------------- Laser Beam ----------------

        private static void ArmLaser(int bet)
        {
            LaserBet = bet;
            _laserDeadline = Time.time + 8f;
            RaidBanner.Show("LASER BEAM", new Color(1f, 0.25f, 0.3f));
            RaidBanner.SetTimer("TAP TO FIRE THE LASER", new Color(1f, 0.5f, 0.5f));
            Host.StartCoroutine(Host.LaserTimeout());
        }

        private IEnumerator LaserTimeout()
        {
            while (LaserArmed && Time.time < _laserDeadline)
            {
                RaidBanner.SetTimer($"TAP TO FIRE THE LASER  {Mathf.CeilToInt(_laserDeadline - Time.time)}", new Color(1f, 0.5f, 0.5f));
                yield return null;
            }
            if (LaserArmed)
            {
                // Time ran out: fire automatically at the busiest part of the screen.
                var cannon = FindAnyObjectByType<PlayerCannon>();
                Vector3 from = cannon != null ? cannon.MuzzlePosition : GalaxyFx.ViewportToLane(0.5f, 0.05f);
                var fish = GalaxyFx.AliveOnScreen();
                Vector3 to = fish.Count > 0 ? fish[Random.Range(0, fish.Count)].transform.position : GalaxyFx.ViewportToLane(0.5f, 0.8f);
                FireLaser(from, to - from);
            }
        }

        public static void FireLaser(Vector3 from, Vector3 direction)
        {
            if (!LaserArmed) return;
            int bet = LaserBet;
            LaserBet = 0;
            RaidBanner.ClearTimer();
            Host.StartCoroutine(Host.LaserRoutine(from, direction.normalized, bet));
        }

        private IEnumerator LaserRoutine(Vector3 from, Vector3 dir, int bet)
        {
            Vector3 to = from + dir * 90f;
            GalaxyFx.Beam(from, to, new Color(1f, 0.15f, 0.25f), 2.4f, 0.9f);
            GalaxyFx.Beam(from, to, Color.white, 0.7f, 0.9f);
            GalaxyFx.Shake(0.45f, 0.7f);
            long total = 0;
            foreach (var f in GalaxyFx.AliveOnScreen())
            {
                Vector2 p = Flat(f.transform.position), o = Flat(from), d2 = Flat(dir).normalized;
                float along = Vector2.Dot(p - o, d2);
                if (along < 0f) continue;
                float off = (p - (o + d2 * along)).magnitude;
                if (off > 2.2f + f.Radius * 0.5f) continue;
                if (Random.value < (f.IsBoss ? 0.15f : 0.8f)) total += f.Capture(bet, CaptureSource.Effect);
            }
            yield return new WaitForSeconds(1.0f);
            RaidBanner.ShowWin("LASER BEAM", total, Gold);
        }

        // ---------------- Breaking Drill ----------------

        private IEnumerator BreakingDrill(Vector3 start, int bet)
        {
            RaidBanner.Show("BREAKING DRILL", new Color(0.6f, 0.8f, 1f));
            var drill = new GameObject("FX_Drill");
            drill.transform.position = start;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(drill.transform, false);
            body.transform.localScale = new Vector3(0.9f, 1.4f, 0.9f);
            body.transform.localRotation = Quaternion.Euler(90, 0, 0);
            body.GetComponent<Renderer>().sharedMaterial = GalaxyFx.GlowMaterial(new Color(0.6f, 0.8f, 1f), 3f);

            Vector3 vel = new Vector3(Random.Range(-1f, 1f), Random.Range(0.4f, 1f), 0f).normalized * 20f;
            var touched = new HashSet<FishCreature>();
            long total = 0;
            float t = 0f, sparkle = 0f;
            while (t < 5f)
            {
                t += Time.deltaTime;
                drill.transform.position += vel * Time.deltaTime;
                drill.transform.rotation = Quaternion.LookRotation(vel) * Quaternion.Euler(0, 0, t * 1500f);

                // bounce off the screen edges
                var cam = Camera.main;
                if (cam != null)
                {
                    var v = cam.WorldToViewportPoint(drill.transform.position);
                    if ((v.x < 0.03f && vel.x < 0) || (v.x > 0.97f && vel.x > 0)) vel.x = -vel.x;
                    if ((v.y < 0.08f && vel.y < 0) || (v.y > 0.97f && vel.y > 0)) vel.y = -vel.y;
                }

                foreach (var f in GalaxyFx.AliveOnScreen())
                {
                    if (touched.Contains(f)) continue;
                    if (Flat(f.transform.position - drill.transform.position).sqrMagnitude > Mathf.Pow(1.6f + f.Radius * 0.6f, 2)) continue;
                    touched.Add(f);
                    if (Random.value < (f.IsBoss ? 0.12f : 0.55f)) total += f.Capture(bet, CaptureSource.Effect);
                }

                sparkle -= Time.deltaTime;
                if (sparkle <= 0f)
                {
                    sparkle = 0.07f;
                    GalaxyFx.Flash(drill.transform.position, 0.9f, new Color(0.7f, 0.85f, 1f), 0.25f, 4f);
                }
                yield return null;
            }

            Vector3 end = drill.transform.position;
            Destroy(body.GetComponent<Renderer>().sharedMaterial);
            Destroy(drill);
            GalaxyFx.Flash(end, 6.5f, new Color(0.6f, 0.8f, 1f), 0.6f, 6f);
            GalaxyFx.Shake(0.45f, 0.5f);
            total += CaptureIn(end, 6.5f, bet, 0.8f, 0.15f, touched);
            yield return new WaitForSeconds(0.5f);
            RaidBanner.ShowWin("BREAKING DRILL", total, Gold);
        }

        // ---------------- Lightning Chain ----------------

        private IEnumerator LightningChain(Vector3 pos, int bet)
        {
            RaidBanner.Show("LIGHTNING CHAIN", new Color(0.5f, 0.85f, 1f));
            WinBanner.Show("Coin_Rush", 2f);
            FishShooter.Audio.SoundManager.Instance?.PlayImported("Weapons/Quantum_Railgun_Fire", 1.1f);
            int links = Random.Range(4, 11);
            Vector3 last = pos;
            long total = 0;
            for (int i = 0; i < links; i++)
            {
                FishCreature next = null;
                float best = 16f * 16f;
                foreach (var f in GalaxyFx.AliveOnScreen())
                {
                    if (f.IsBoss || (f.Def != null && f.Def.IsSpecial)) continue;
                    float d = (f.transform.position - last).sqrMagnitude;
                    if (d < best) { best = d; next = f; }
                }
                if (next == null) break;
                Vector3 p = next.transform.position;
                GalaxyFx.Bolt(last, p, new Color(0.55f, 0.85f, 1f), 0.35f, 0.4f);
                GalaxyFx.Bolt(last, p, Color.white, 0.12f, 0.3f);
                GalaxyFx.Flash(p, 1.6f, new Color(0.5f, 0.85f, 1f), 0.3f, 5f);
                total += next.Capture(bet, CaptureSource.Effect);
                last = p;
                yield return new WaitForSeconds(0.14f);
            }
            yield return new WaitForSeconds(0.3f);
            RaidBanner.ShowWin("LIGHTNING CHAIN", total, Gold);
        }

        // ---------------- Vortex ----------------

        private IEnumerator Vortex(Vector3 center, string id, int bet)
        {
            RaidBanner.Show("VORTEX", new Color(0.3f, 1f, 0.6f));
            CasinoFx.Play(CasinoFx.Kind.Vortex, center, 10f, 1.6f, 0.3f, 1.15f, 420f);   // the whirlpool itself
            var same = new List<FishCreature>();
            foreach (var f in GalaxyFx.AliveOnScreen())
                if (f.Def != null && f.Def.Id == id) same.Add(f);

            // Pull them into the whirlpool
            foreach (var f in same)
            {
                var mover = f.GetComponent<FishPathMovement>();
                if (mover != null) mover.enabled = false;
            }
            float t = 0f;
            var start = new List<Vector3>();
            foreach (var f in same) start.Add(f.transform.position);
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.1f);
                for (int i = 0; i < same.Count; i++)
                {
                    if (same[i] == null || same[i].IsDead) continue;
                    Vector3 off = start[i] - center;
                    float ang = k * 540f;
                    Vector3 spun = Quaternion.AngleAxis(ang, Vector3.forward) * off;
                    same[i].transform.position = center + spun * (1f - k * 0.9f);
                }
                if (Random.value < 0.4f) GalaxyFx.Flash(center + (Vector3)Random.insideUnitCircle * 3f, 0.8f, new Color(0.3f, 1f, 0.6f), 0.3f, 4f);
                yield return null;
            }
            GalaxyFx.Flash(center, 4f, new Color(0.3f, 1f, 0.6f), 0.5f, 5f);
            long total = 0;
            foreach (var f in same)
                if (f != null && !f.IsDead) total += f.Capture(bet, CaptureSource.Effect);
            yield return new WaitForSeconds(0.3f);
            RaidBanner.ShowWin("VORTEX", total, Gold);
        }

        // ---------------- Thunder Dragon ----------------

        private IEnumerator ThunderDragon(Vector3 pos, int bet)
        {
            int mult = GalaxyRaidRules.ThunderMultipliers[Random.Range(0, GalaxyRaidRules.ThunderMultipliers.Length)];
            RaidBanner.Show("THUNDER DRAGON", new Color(0.45f, 0.85f, 1f), 2.4f);
            WinBanner.Show("Boss_Bonus", 2.4f);
            FishShooter.Audio.SoundManager.Instance?.PlayImported("Weapons/Phoenix_Strike_Fire", 1f);
            GalaxyFx.Shake(0.6f, 2.0f);
            yield return new WaitForSeconds(0.6f);
            RaidBanner.Show("x" + mult, new Color(1f, 0.9f, 0.3f), 1.6f);

            long total = 0;
            var targets = GalaxyFx.AliveOnScreen();
            foreach (var f in targets)
            {
                if (f == null || f.IsDead) continue;
                Vector3 p = f.transform.position;
                Vector3 sky = new Vector3(p.x + Random.Range(-6f, 6f), GalaxyFx.ViewportToLane(0.5f, 1.05f).y, p.z);
                GalaxyFx.Bolt(sky, p, new Color(0.5f, 0.85f, 1f), 0.5f, 0.45f, 14, 1.4f);
                GalaxyFx.Bolt(sky, p, Color.white, 0.15f, 0.35f, 14, 1.2f);
                if (Random.value < (f.IsBoss ? 0.12f : 0.4f))
                {
                    GalaxyFx.Flash(p, 2f, new Color(0.5f, 0.85f, 1f), 0.35f, 6f);
                    total += f.Capture(bet, CaptureSource.Effect, mult);
                }
                yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(0.6f);
            RaidBanner.ShowWin("THUNDER DRAGON x" + mult, total, Gold, 3f);
        }

        // ---------------- Awaken Attack (Power Up bosses) ----------------

        public static void AwakenAttack(Vector3 pos, string bossName, int multiplier)
        {
            RaidBanner.Show($"AWAKEN ATTACK x{multiplier}", new Color(1f, 0.4f, 0.2f), 2.4f);
            WinBanner.Show("Boss_Bonus", 2.4f);
            FishShooter.Audio.SoundManager.Instance?.PlayBossAttack(bossName);
            GalaxyFx.Flash(pos, 9f, new Color(1f, 0.45f, 0.15f), 0.9f, 7f);
            GalaxyFx.Shake(0.7f, 1.0f);
        }

        // ---------------- Rockets ----------------

        public static void Rockets(Vector3 from, int bet)
        {
            var targets = GalaxyFx.AliveOnScreen();
            if (targets.Count == 0) return;
            RaidBanner.Show("ROCKETS!", new Color(1f, 0.4f, 0.3f), 1.2f);
            for (int i = 0; i < 3; i++)
                Host.StartCoroutine(Host.RocketRoutine(from, targets[Random.Range(0, targets.Count)], bet, i * 0.12f));
        }

        private IEnumerator RocketRoutine(Vector3 from, FishCreature target, int bet, float delay)
        {
            yield return new WaitForSeconds(delay);
            var go = new GameObject("Rocket");              // drawn as a flying Inferno Meteor
            go.transform.position = from;
            CasinoFx.AttachMeteor(go, 4.2f);
            Material mat = null;
            Vector3 vel = (Vector3.up + (Vector3)Random.insideUnitCircle * 0.6f).normalized * 12f;
            float t = 0f;
            while (t < 2.5f)
            {
                t += Time.deltaTime;
                Vector3 goal = target != null && !target.IsDead ? target.transform.position : go.transform.position + vel;
                Vector3 want = (goal - go.transform.position).normalized * 30f;
                vel = Vector3.Lerp(vel, want, Mathf.Clamp01(Time.deltaTime * 5f));
                go.transform.position += vel * Time.deltaTime;
                go.transform.up = vel.normalized;
                if (target != null && !target.IsDead && (goal - go.transform.position).magnitude < 1f + Time.deltaTime * 30f) break;
                yield return null;
            }
            Vector3 hit = go.transform.position;
            if (mat != null) Destroy(mat);
            Destroy(go);
            NetExplosion.Spawn(hit, 2.5f, 0f, bet); // free net, same bet
            GalaxyFx.Flash(hit, 2f, new Color(1f, 0.5f, 0.2f), 0.3f, 5f);
        }
    }
}
