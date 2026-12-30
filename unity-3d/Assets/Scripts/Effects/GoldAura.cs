using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// A pulsing gold glow behind big and boss characters, so the rare ones stand out (reference video 2).
    /// Cosmetic only.
    /// </summary>
    public class GoldAura : MonoBehaviour
    {
        private static Sprite _sprite;
        private Transform _glow;
        private SpriteRenderer _sr;
        private float _size, _phase;

        public static void Attach(FishCreature fish)
        {
            var d = fish.Def;
            if (d == null || d.Tier != CharacterTier.Large || d.IsBoss) return;   // large characters only: bosses carry no bubble (owner, 2026-12-30)
            if (fish.GetComponent<GoldAura>() != null) return;
            var a = fish.gameObject.AddComponent<GoldAura>();
            a._size = Mathf.Max(3f, fish.Radius * (d.IsBoss ? 3.2f : 2.6f));
            a.Build(d.IsBoss);
        }

        private void Build(bool boss)
        {
            if (_sprite == null)
            {
                var t = ArcadeFx.Radial(128, new Color(1f, 0.85f, 0.35f, boss ? 0.55f : 0.4f), new Color(1f, 0.6f, 0.1f, 0f), 1.4f);
                _sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
            }
            var go = new GameObject("GoldAura");
            _glow = go.transform;
            _glow.SetParent(transform, false);
            _sr = go.AddComponent<SpriteRenderer>();
            _sr.sprite = _sprite;
            _sr.sortingOrder = -5;
            _phase = Random.value * 6f;
        }

        private void LateUpdate()
        {
            if (_glow == null) return;
            var cam = Camera.main;
            if (cam != null)
            {
                _glow.rotation = cam.transform.rotation;
                _glow.position = transform.position + cam.transform.forward * 1.5f;   // just behind the character
            }
            float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 3f + _phase);
            Vector3 parent = transform.lossyScale;
            float inv = 1f / Mathf.Max(0.001f, Mathf.Abs(parent.x));
            _glow.localScale = Vector3.one * _size * pulse * inv;
        }
    }
}
