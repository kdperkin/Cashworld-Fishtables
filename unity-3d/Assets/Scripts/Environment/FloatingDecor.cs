using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// Background scenery that moves on its own: floating crystal rocks (bob, tumble, drift), creatures that swim
    /// across the far background and wrap around, and jellyfish that pulse as they rise. Not shootable.
    /// Faded in and out with its background by CosmicBackdropDirector.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class FloatingDecor : MonoBehaviour
    {
        public enum Motion { Float, Swim, Rise }
        public Motion motion = Motion.Float;
        [Tooltip("Swim: units per second (negative = to the left). Rise: units per second upward.")] public float speed = 2f;
        [Tooltip("Swim wraps between -range and +range on x; Rise wraps on y.")] public float range = 90f;
        public float bob = 1.2f, bobSpeed = 0.35f;
        [Tooltip("Degrees per second of slow tumbling (rocks).")] public float tumble = 4f;
        [Tooltip("Which way the art faces: +1 right, -1 left.")] public int artFaces = 1;
        public Color tint = Color.white;
        [Range(0, 1)] public float haze = 0.2f;
        public Color hazeColor = new Color(0.2f, 0.2f, 0.45f);

        private SpriteRenderer _sr;
        private Vector3 _home, _scale;
        private float _fade = 1f, _seed, _travel;
        private bool _ready;

        private void Init()
        {
            if (_ready) return;
            _sr = GetComponent<SpriteRenderer>();
            _home = transform.localPosition;
            _scale = transform.localScale;
            _seed = (Mathf.Abs(_home.x * 13.1f + _home.y * 7.7f) % 10f);
            _ready = true;
            Apply();
        }

        private void OnEnable() { Init(); }

        public void SetFade(float f) { Init(); _fade = Mathf.Clamp01(f); Apply(); }

        private void Apply()
        {
            var c = Color.Lerp(tint, hazeColor, haze);
            c.a = tint.a * _fade;
            _sr.color = c;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            Init();
            float t = Time.time + _seed * 3f;
            Vector3 p = _home;
            switch (motion)
            {
                case Motion.Float:
                    p += new Vector3(Mathf.Sin(t * bobSpeed * 0.7f) * bob * 0.6f, Mathf.Sin(t * bobSpeed) * bob, 0f);
                    transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.05f) * 25f + t * tumble * 0.2f);
                    transform.localScale = _scale * (1f + Mathf.Sin(t * 0.4f) * 0.015f);
                    break;
                case Motion.Swim:
                    _travel += speed * Time.deltaTime;
                    float x = Mathf.Repeat(_home.x + _travel + range, range * 2f) - range;
                    p = new Vector3(x, _home.y + Mathf.Sin(t * bobSpeed) * bob, _home.z);
                    int dir = speed >= 0 ? 1 : -1;
                    transform.localScale = new Vector3(_scale.x * (dir == artFaces ? 1f : -1f), _scale.y * (1f + Mathf.Sin(t * 2.2f) * 0.02f), _scale.z);
                    transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * bobSpeed) * 4f * dir);
                    break;
                case Motion.Rise:
                    _travel += speed * Time.deltaTime;
                    float y = Mathf.Repeat(_home.y + _travel + range, range * 2f) - range;
                    p = new Vector3(_home.x + Mathf.Sin(t * 0.3f) * bob, y, _home.z);
                    float pulse = Mathf.Sin(t * 1.6f);
                    transform.localScale = new Vector3(_scale.x * (1f + pulse * 0.05f), _scale.y * (1f - pulse * 0.04f), _scale.z);
                    break;
            }
            transform.localPosition = p;
        }
    }
}
