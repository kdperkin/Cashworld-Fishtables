using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Side cannons at the bottom corners of the screen, three per side. Purely cosmetic:
    /// they stay hidden when idle, flash the blue beam on each shot, and on a big win show a word
    /// (never a full-screen picture). Outcomes are decided by the game, never by these blasters.
    /// </summary>
    public class SideBlasters : MonoBehaviour
    {
        [SerializeField] private Image _left;
        [SerializeField] private Image _right;
        [SerializeField] private Sprite _blueFire;
        [SerializeField] private Sprite _orangeFire;
        [SerializeField] private Image _coinsImage;   // overlay shown during a big-win celebration
        [SerializeField] private Image _burstImage;   // no longer shown; kept so existing scene links still work
        [SerializeField] private float _flashSeconds = 0.12f;
        [SerializeField] private float _celebrateSeconds = 1.5f;
        [Tooltip("Extra blasters added to each side, next to the original one.")]
        [SerializeField] private int _extraPerSide = 2;
        [Tooltip("Words shown on a big win. One is picked at random.")]
        [SerializeField] private string[] _words = { "BIG WIN!", "MEGA WIN!", "SUPER WIN!" };

        public static SideBlasters Instance { get; private set; }

        private readonly List<Image> _leftAll = new List<Image>();
        private readonly List<Image> _rightAll = new List<Image>();
        private TextMeshProUGUI _word;
        private float _fireUntil;
        private float _celebrateUntil;
        private float _wordUntil;
        private bool _shownFire;   // true while the blasters are showing
        private Sprite _idleSprite; // the blaster as it sits at rest, shown whenever not firing
        private bool _endCopies;    // true when the corner copies of the middle blaster are used

        private void Awake()
        {
            Instance = this;
            BuildWord();
            // Corner copies of the middle SPACE BLASTER (built here so it always runs with this scene).
            if (CornerBlasters.BuildNow())
            {
                Debug.Log("[SideBlasters] corner copies built; hiding the small mid-screen blasters.");
                if (_left != null) _left.gameObject.SetActive(false);
                if (_right != null) _right.gameObject.SetActive(false);
                _endCopies = true;
                return;
            }
            // Preferred: copy the middle SPACE BLASTER and place one copy at each bottom corner.
            var center = GameObject.Find("SpaceBlaster");
            var centerImg = center != null ? center.GetComponentInChildren<Image>(true) : null;
            if (centerImg != null)
            {
                Debug.Log("[SideBlasters] copying middle blaster (UI Image) to both corners.");
                BuildEndCopies(centerImg);
                return;
            }
            var centerSr = center != null ? center.GetComponentInChildren<SpriteRenderer>(true) : null;
            var canvas = GetComponentInParent<Canvas>();
            if (centerSr != null && centerSr.sprite != null && canvas != null)
            {
                Debug.Log("[SideBlasters] middle blaster is a sprite; making UI copies at both corners.");
                BuildSpriteCorners(centerSr.sprite, canvas.transform);
                return;
            }
            Debug.LogWarning("[SideBlasters] SpaceBlaster not found as UI or sprite; using the small side blasters.");
            if (_left != null) _idleSprite = _left.sprite;
            if (_right != null && _idleSprite == null) _idleSprite = _right.sprite;
            if (_left != null) BuildSide(_left, _leftAll, -1f);
            if (_right != null) BuildSide(_right, _rightAll, 1f);
            SetVisible(true, null);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Makes two UI copies of the middle blaster's sprite, one at each bottom corner.</summary>
        private void BuildSpriteCorners(Sprite sprite, Transform canvasRoot)
        {
            _endCopies = true;
            if (_left != null) _left.gameObject.SetActive(false);
            if (_right != null) _right.gameObject.SetActive(false);
            for (int side = 0; side < 2; side++)
            {
                var go = new GameObject(side == 0 ? "BlasterCornerLeft" : "BlasterCornerRight", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvasRoot, false);
                var img = go.GetComponent<Image>();
                img.sprite = sprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                float ax = side == 0 ? 0f : 1f;
                rt.anchorMin = rt.anchorMax = new Vector2(ax, 0f);
                rt.pivot = new Vector2(ax, 0f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(360f, 260f);
            }
        }

        /// <summary>Copies the middle blaster and places one copy at each bottom corner of the screen.</summary>
        private void BuildEndCopies(Image center)
        {
            _endCopies = true;
            // hide the small mid-screen blasters so only the corner copies show
            if (_left != null) _left.gameObject.SetActive(false);
            if (_right != null) _right.gameObject.SetActive(false);
            var src = center.rectTransform;
            Vector2 size = src.rect.size;
            for (int side = 0; side < 2; side++)
            {
                var copy = Instantiate(center.gameObject, center.transform.parent);
                copy.name = side == 0 ? "BlasterCornerLeft" : "BlasterCornerRight";
                copy.SetActive(true);
                var rt = copy.GetComponent<RectTransform>();
                float ax = side == 0 ? 0f : 1f;
                rt.anchorMin = rt.anchorMax = new Vector2(ax, 0f);
                rt.pivot = new Vector2(ax, 0f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = size;
                rt.localScale = src.localScale;
            }
        }

        /// <summary>Copies the original blaster outward so each side shows three.</summary>
        private void BuildSide(Image original, List<Image> all, float direction)
        {
            all.Add(original);
            var rt = original.rectTransform;
            float step = rt.rect.width * 1.05f;
            for (int i = 1; i <= _extraPerSide; i++)
            {
                var copy = Instantiate(original, original.transform.parent);
                copy.name = original.name + "_Extra" + i;
                copy.gameObject.SetActive(true);
                copy.rectTransform.anchoredPosition = rt.anchoredPosition + new Vector2(step * direction * i, 0f);
                all.Add(copy);
            }
        }

        private void BuildWord()
        {
            if (_burstImage == null) return;
            _burstImage.enabled = false;
            var go = new GameObject("BigWinWord", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_burstImage.transform.parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 120f);
            rt.sizeDelta = new Vector2(900f, 200f);
            _word = go.GetComponent<TextMeshProUGUI>();
            _word.alignment = TextAlignmentOptions.Center;
            _word.fontSize = 120f;
            _word.fontStyle = FontStyles.Bold;
            _word.color = new Color(1f, 0.85f, 0.3f);
            _word.outlineWidth = 0.25f;
            _word.outlineColor = new Color32(40, 10, 60, 255);
            _word.raycastTarget = false;
            go.SetActive(false);
        }

        /// <summary>Called on every shot. Flashes the blue beam briefly.</summary>
        public void Fire()
        {
            _fireUntil = Time.time + _flashSeconds;
        }

        /// <summary>Called on a big win. Plays orange fire with coins and shows a word for a moment.</summary>
        public void Celebrate()
        {
            _celebrateUntil = Time.time + _celebrateSeconds;
            if (_word != null && _words != null && _words.Length > 0)
            {
                _word.text = _words[Random.Range(0, _words.Length)];
                _word.gameObject.SetActive(true);
                _wordUntil = Time.time + _celebrateSeconds;
            }
        }

        private void Update()
        {
            if (_endCopies)
            {
                if (_coinsImage != null) _coinsImage.enabled = Time.time < _celebrateUntil;
                if (_word != null && Time.time >= _wordUntil && _word.gameObject.activeSelf) _word.gameObject.SetActive(false);
                return;
            }
            bool celebrating = Time.time < _celebrateUntil;
            bool firing = Time.time < _fireUntil;
            if (celebrating || firing) SetVisible(true, celebrating ? _orangeFire : _blueFire);
            else SetVisible(true, _idleSprite);
            if (_coinsImage != null) _coinsImage.enabled = celebrating;
            if (_word != null && Time.time >= _wordUntil && _word.gameObject.activeSelf) _word.gameObject.SetActive(false);
        }

        /// <summary>Shows every blaster, with the fire or idle picture.</summary>
        private void SetVisible(bool visible, Sprite fire)
        {
            _shownFire = visible;
            foreach (var img in _leftAll) Apply(img, visible, fire);
            foreach (var img in _rightAll) Apply(img, visible, fire);
        }

        private static void Apply(Image img, bool visible, Sprite fire)
        {
            if (img == null) return;
            img.enabled = visible;
            if (visible && fire != null) img.sprite = fire;
        }
    }
}
