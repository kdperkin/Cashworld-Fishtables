using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Two side cannons at the bottom corners of the screen. Purely cosmetic: they show the idle cannon,
    /// flash the blue beam on each shot, and celebrate with fire and coins on a big win.
    /// Outcomes are decided by the game, never by these blasters.
    /// </summary>
    public class SideBlasters : MonoBehaviour
    {
        [SerializeField] private Image _left;
        [SerializeField] private Image _right;
        [SerializeField] private Sprite _idle;
        [SerializeField] private Sprite _blueFire;
        [SerializeField] private Sprite _orangeFire;
        [SerializeField] private Image _coinsImage;   // overlay shown during a big-win celebration
        [SerializeField] private Image _burstImage;   // big-win burst shown in the middle of the screen
        [SerializeField] private Sprite[] _bursts;    // burst variations, picked at random
        [SerializeField] private float _burstSeconds = 0.9f;
        [SerializeField] private float _flashSeconds = 0.12f;
        [SerializeField] private float _celebrateSeconds = 1.5f;

        public static SideBlasters Instance { get; private set; }

        private float _fireUntil;
        private float _celebrateUntil;
        private float _burstUntil;
        private Sprite _shown;

        private void Awake()
        {
            Instance = this;
            Show(_idle);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Called on every shot. Flashes the blue beam briefly.</summary>
        public void Fire()
        {
            _fireUntil = Time.time + _flashSeconds;
        }

        /// <summary>Called on a big win. Plays orange fire with coins for a moment.</summary>
        public void Celebrate()
        {
            _celebrateUntil = Time.time + _celebrateSeconds;
            if (_burstImage != null && _bursts != null && _bursts.Length > 0)
            {
                _burstImage.sprite = _bursts[Random.Range(0, _bursts.Length)];
                _burstImage.enabled = true;
                _burstUntil = Time.time + _burstSeconds;
            }
        }

        private void Update()
        {
            bool celebrating = Time.time < _celebrateUntil;
            Sprite next = celebrating ? _orangeFire
                        : Time.time < _fireUntil ? _blueFire
                        : _idle;
            Show(next);
            if (_coinsImage != null) _coinsImage.enabled = celebrating;
            if (_burstImage != null && Time.time >= _burstUntil) _burstImage.enabled = false;
        }

        private void Show(Sprite s)
        {
            if (s == null || s == _shown) return;
            _shown = s;
            if (_left != null) _left.sprite = s;
            if (_right != null) _right.sprite = s;
        }
    }
}
