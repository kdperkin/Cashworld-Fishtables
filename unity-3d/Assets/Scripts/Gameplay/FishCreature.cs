using System;
using System.Collections;
using UnityEngine;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    public class FishCreature : MonoBehaviour
    {
        [Header("Species Config")]
        [SerializeField] private string speciesName = "Cosmic Fish";
        [SerializeField] private int baseRewardMultiplier = 5; // Reward = Bet * baseRewardMultiplier
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private bool isBoss = false;

        [Header("Feedback")]
        [SerializeField] private Color rewardColor = new Color(1.0f, 0.85f, 0.2f);

        private float _currentHealth;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _propBlock;
        private Coroutine _flashCoroutine;
        private bool _isDead = false;
        private Vector3 _baseScale;

        public string SpeciesName => speciesName;
        public int BaseRewardMultiplier => baseRewardMultiplier;
        public bool IsBoss => isBoss;
        public bool IsDead => _isDead;
        public float HealthNormalized => Mathf.Clamp01(_currentHealth / maxHealth);

        public event Action<FishCreature> OnDied;

        private void Awake()
        {
            _currentHealth = maxHealth;
            _renderers = GetComponentsInChildren<Renderer>();
            _propBlock = new MaterialPropertyBlock();
            _baseScale = transform.localScale;

            // Ensure collider
            if (GetComponent<Collider>() == null && GetComponentInChildren<Collider>() == null)
            {
                var col = gameObject.AddComponent<SphereCollider>();
                col.radius = 1.0f;
            }
        }

        public void Setup(string name, int multiplier, float health, bool boss, Color color)
        {
            speciesName = name;
            baseRewardMultiplier = multiplier;
            maxHealth = health;
            _currentHealth = health;
            isBoss = boss;
            rewardColor = color;
        }

        public void TakeDamage(float damage, int betValue)
        {
            if (_isDead) return;

            _currentHealth -= damage;
            SoundManager.Instance?.PlayHit();

            if (_flashCoroutine != null) StopCoroutine(_flashCoroutine);
            _flashCoroutine = StartCoroutine(HitFlashRoutine());

            if (_currentHealth <= 0f)
            {
                Die(betValue);
            }
        }

        private IEnumerator HitFlashRoutine()
        {
            // Flash bright white-cyan
            Color hitColor = Color.white * 3f;
            SetEmissionColor(hitColor);
            yield return new WaitForSeconds(0.08f);
            SetEmissionColor(Color.clear);
        }

        private void SetEmissionColor(Color color)
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].GetPropertyBlock(_propBlock);
                    _propBlock.SetColor("_EmissionColor", color);
                    _renderers[i].SetPropertyBlock(_propBlock);
                }
            }
        }

        private void Die(int betValue)
        {
            if (_isDead) return;
            _isDead = true;

            long totalWon = (long)betValue * baseRewardMultiplier;
            GameManager.Instance?.RegisterFishCatch(this, totalWon);

            string popup = isBoss ? $"★ {speciesName} ★\n+{totalWon:N0}!" : $"+{totalWon:N0}";
            FloatingText.Spawn(transform.position + Vector3.up * 0.5f, popup, rewardColor, isBoss ? 12f : 8f);

            OnDied?.Invoke(this);
            StartCoroutine(DeathAnimationRoutine());
        }

        private IEnumerator DeathAnimationRoutine()
        {
            // Spin, glow brightly and shrink into cosmic particles
            float duration = 0.6f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                transform.localScale = Vector3.Lerp(_baseScale, Vector3.zero, t);
                transform.Rotate(Vector3.up, 720f * Time.deltaTime, Space.World);
                SetEmissionColor(Color.Lerp(rewardColor * 4f, Color.white * 6f, t));
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
