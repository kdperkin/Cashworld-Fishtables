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

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _netMaterial = new Material(urpLit);
            _netMaterial.SetFloat("_Surface", 1.0f); // Transparent
            _netMaterial.SetColor("_BaseColor", new Color(0.2f, 0.9f, 1.0f, 0.3f));
            _netMaterial.SetColor("_EmissionColor", new Color(0.1f, 0.8f, 1.0f) * 3.0f);
            _netMaterial.EnableKeyword("_EMISSION");
            _renderer.sharedMaterial = _netMaterial;
        }

        public void Setup(float radius, float damage, int bet)
        {
            _maxRadius = radius;
            _damage = damage;
            _betValue = bet;
            transform.localScale = Vector3.one * 0.1f;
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
                if (_hitCreatures.Count == 0 && !_rolled)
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
    }
}
