using System.Collections.Generic;
using UnityEngine;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    public class NetExplosion : MonoBehaviour
    {
        private float _maxRadius = 2.5f;
        private float _currentRadius = 0.2f;
        private float _expandDuration = 0.35f;
        private float _fadeDuration = 0.25f;
        private float _elapsed = 0f;
        private float _damage = 25f;
        private int _betValue = 20;
        private bool _hitsDone;
        private bool _rolled;
        private bool _prizeMode;        // true when the shot was decided up front (see SpawnForShot)
        private CharacterDef _prize;
        private ShotTicket _ticket;            // server-decided shot; the net waits for the answer
        private const float ServerWaitSeconds = 8f;
        private float _waited;
        private HashSet<FishCreature> _hitCreatures = new HashSet<FishCreature>();
        private MeshRenderer _renderer;
        private Material _netMaterial;

        private void Awake()
        {
            var filter = gameObject.AddComponent<MeshFilter>();
            _renderer = gameObject.AddComponent<MeshRenderer>();

            // Translucent glowing sphere for the energy net
            var spherePrimitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            filter.sharedMesh = spherePrimitive.GetComponent<MeshFilter>().sharedMesh;
            Destroy(spherePrimitive);

            _netMaterial = RuntimeMaterials.New("GlowLitTransparent", "Universal Render Pipeline/Lit");
            _netMaterial.SetFloat("_Surface", 1.0f); // Transparent
            _netMaterial.SetColor("_BaseColor", new Color(0.2f, 0.9f, 1.0f, 0.3f));
            _netMaterial.SetColor("_EmissionColor", new Color(0.1f, 0.8f, 1.0f) * 3.0f);
            _netMaterial.EnableKeyword("_EMISSION");
            _renderer.sharedMaterial = _netMaterial;
            _renderer.enabled = false;   // no glowing ball over the characters; the catch effects show the hit
        }

        public void Setup(float radius, float damage, int bet)
        {
            _maxRadius = radius;
            _damage = damage;
            _betValue = bet;
            transform.localScale = Vector3.one * 0.1f;
            CasinoFx.HitSpark(transform.position);   // every shot that lands gets a small spark
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;

            if (!_hitsDone)
            {
                // Grow the net. On the last expanding frame (or a long frame) check at full size so no hit is skipped.
                bool lastExpandFrame = _elapsed >= _expandDuration;
                float t = Mathf.Clamp01(_elapsed / _expandDuration);
                _currentRadius = Mathf.Lerp(0.2f, _maxRadius, Mathf.Sin(t * Mathf.PI * 0.5f));
                transform.localScale = Vector3.one * (_currentRadius * 2f);

                // Everything inside the full net is rolled once, on the first frame.
                // The bet is shared between everything the net touches, so one shot never pays more than RTP on average.
                if (_ticket != null)
                {
                    // Hold the net open until the server answers (or gives up)
                    if (!_ticket.Done && _waited < ServerWaitSeconds)
                    {
                        _waited += Time.deltaTime;
                        _elapsed = Mathf.Min(_elapsed, _expandDuration * 0.95f);
                        return;
                    }
                    if (!_rolled) { _rolled = true; PayServerPrize(); }
                }
                else if (_prizeMode)
                {
                    // The shot was decided when it was fired. A winning shot pays its character; a losing shot pays nothing.
                    if (!_rolled)
                    {
                        _rolled = true;
                        PayPrize();
                    }
                }
                else if (_hitCreatures.Count == 0 && !_rolled)
                {
                    _rolled = true;
                    Collider[] hits = Physics.OverlapSphere(transform.position, _maxRadius);
                    foreach (var hit in hits)
                    {
                        var fish = hit.GetComponentInParent<FishCreature>();
                        if (fish != null && !fish.IsDead) _hitCreatures.Add(fish);
                    }
                    int shared = _hitCreatures.Count;
                    foreach (var fish in _hitCreatures) fish.OnNetHit(_betValue, shared);
                }

                if (lastExpandFrame) _hitsDone = true;
                return;
            }

            if (_elapsed <= _expandDuration + _fadeDuration)
            {
                float fadeT = (_elapsed - _expandDuration) / _fadeDuration;
                Color baseC = new Color(0.2f, 0.9f, 1.0f, Mathf.Lerp(0.3f, 0f, fadeT));
                Color emitC = Color.Lerp(new Color(0.1f, 0.8f, 1.0f) * 3f, Color.clear, fadeT);
                _netMaterial.SetColor("_BaseColor", baseC);
                _netMaterial.SetColor("_EmissionColor", emitC);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        public static void Spawn(Vector3 pos, float radius, float damage, int bet)
        {
            var go = new GameObject("NetExplosion");
            go.transform.position = pos;
            var net = go.AddComponent<NetExplosion>();
            net.Setup(radius, damage, bet);
        }

        /// <summary>
        /// A net from a shot that was decided when it was fired. prize = the character it wins, or null if it wins nothing.
        /// </summary>
        public static void SpawnForShot(Vector3 pos, float radius, int bet, CharacterDef prize)
        {
            var go = new GameObject("NetExplosion");
            go.transform.position = pos;
            var net = go.AddComponent<NetExplosion>();
            net.Setup(radius, 0f, bet);
            net._prizeMode = true;
            net._prize = prize;
        }

        /// <summary>A net from a shot the server is deciding. See ShotTicket.</summary>
        public static void SpawnForServerShot(Vector3 pos, float radius, int bet, ShotTicket ticket)
        {
            var go = new GameObject("NetExplosion");
            go.transform.position = pos;
            var net = go.AddComponent<NetExplosion>();
            net.Setup(radius, 0f, bet);
            net._ticket = ticket;
        }

        private void PayServerPrize()
        {
            var t = _ticket;
            if (t.Done && !t.Failed && t.Targeted)
            {
                // Target-based catch: the server rolled this shot against the character the player shot.
                // A catch defeats that character. A hit that does not catch lowers its health bar. Nothing else is touched.
                bool alive = t.Target != null && !t.Target.IsDead;
                if (t.Prize == null || t.WinCents <= 0) { if (alive) t.Target.ServerHit(_betValue); return; }
                var aimed = alive ? t.Target : FishSpawner.FindAlive(t.Prize);   // it left the screen: another of the same kind
                if (aimed != null) aimed.CaptureServer(_betValue, t.WinCents, t.Awaken);
                else GameManager.Instance?.AddWinnings(t.WinCents, null, true);  // none on screen: show the win on its own
                return;
            }
            if (!t.Done || t.Failed || t.Prize == null || t.WinCents <= 0) return;   // no win, or the shot did not go through
            // A level boss that was won is the one on screen: catch that one instead of making a new one at the net
            var fish = t.Prize.IsLevelBoss ? FishSpawner.FindAlive(t.Prize) : null;
            if (fish == null) fish = FishSpawner.Instance != null ? FishSpawner.Instance.SpawnPrize(t.Prize, transform.position) : null;
            if (fish == null)
            {
                // No model to show: still credit the server's win on screen
                GameManager.Instance?.AddWinnings(t.WinCents, null, true);
                return;
            }
            fish.CaptureServer(_betValue, t.WinCents, t.Awaken);
        }

        private void PayPrize()
        {
            if (_prize == null) return;   // a losing shot: nothing is caught
            var fish = _prize.IsLevelBoss ? FishSpawner.FindAlive(_prize) : null;
            if (fish == null) fish = FishSpawner.Instance != null ? FishSpawner.Instance.SpawnPrize(_prize, transform.position) : null;
            if (fish == null)
            {
                Debug.LogWarning($"[GalaxyRaid] No prefab for {_prize.Name}; this winning shot could not be paid.");
                return;
            }
            fish.Capture(_betValue, CaptureSource.Player);
        }
    }
}
