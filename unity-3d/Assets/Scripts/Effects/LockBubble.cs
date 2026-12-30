using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The glowing bubble that circles the character you're locked onto (reference video 2).
    /// Follows the target, pulses gently, and disappears when the lock ends. Cosmetic only.
    /// </summary>
    public class LockBubble : MonoBehaviour
    {
        private static LockBubble _instance;
        private Transform _target;
        private float _radius;
        private Renderer _shell;

        /// <summary>Show the bubble on this target, or hide it (null).</summary>
        public static void Show(FishCreature target)
        {
            if (target != null && target.IsBoss) target = null;   // no bubble around boss characters (owner, 2026-12-30)
            if (_instance == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.name = "LockBubble";
                _instance = go.AddComponent<LockBubble>();
                _instance._shell = go.GetComponent<Renderer>();
                _instance._shell.sharedMaterial = GalaxyFx.GlowMaterial(new Color(0.55f, 0.85f, 1f), 1.6f, 0.22f);
            }
            _instance._target = target != null ? target.transform : null;
            _instance._radius = target != null ? Mathf.Max(1.6f, target.Radius * 1.6f) : 1f;
            _instance.gameObject.SetActive(target != null);
        }

        private void LateUpdate()
        {
            if (_target == null) { gameObject.SetActive(false); return; }
            transform.position = _target.position;
            float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 5f);
            transform.localScale = Vector3.one * _radius * 2f * pulse;
        }
    }
}
