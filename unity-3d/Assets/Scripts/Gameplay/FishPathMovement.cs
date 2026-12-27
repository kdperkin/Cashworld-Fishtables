using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Moves a character along a smooth curved path (Catmull-Rom spline) through the galaxy, with natural motion:
    ///  - fish surge and glide, jellies pulse forward in time with their bell, bosses cruise steadily
    ///  - characters bank into turns and angle slightly toward the camera so their 3D shape shows
    ///  - paths drift nearer and farther from the camera for depth
    ///  - rigid characters (starfish, astronaut, ships) tumble and bob gently
    /// The body bending itself is done by the CashWorld/SwimLit shader; this script gives each character its own swim phase.
    /// </summary>
    public class FishPathMovement : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float speed = 3.5f;
        [SerializeField] private float turnSpeed = 6f;
        [Tooltip("How much characters angle toward the camera (0 = pure side view).")]
        [SerializeField] private float faceCamera = 0.32f;
        [SerializeField] private float maxBank = 28f;

        private Vector3[] _pts;          // padded control points
        private int _segments;
        private float _u;                // 0 .. _segments
        private bool _initialized;
        private float _phase;
        private float _bank;
        private Vector3 _prevTangent;
        private SwimStyle _style = SwimStyle.Fish;
        private float _swimFreq = 7f;
        private bool _boss;
        private Vector3 _bobOffset;
        private float _chaos = 1f;   // per-fish variety: whales and jellies swing and pulse at their own pace

        [Tooltip("0 = follows its route exactly. Small characters drift off it and dart in bursts.")]
        public float Wander;
        private float _seedA, _seedB;
        private Vector3 _lastPos;
        private Vector3 _baseScale = Vector3.one;

        // ---- Attack lunge (level bosses): halfway across, charge at the screen, shake, pull back, carry on ----
        [Header("Attack lunge")]
        public bool AttackLunge;
        [SerializeField] private float lungeAt = 0.45f;        // how far along the path (0..1)
        [SerializeField] private float lungeReach = 0.45f;     // share of the distance to the camera it closes
        private float _lungeT = -1f;
        private bool _lunged;
        private Vector3 _lungeOffset;
        private const float LungeIn = 0.7f, LungeHold = 0.6f, LungeOut = 1.1f;

        private bool Presents => _style == SwimStyle.Crawl || _style == SwimStyle.Upright || _style == SwimStyle.Tentacle;

        public void InitializePath(Vector3[] waypoints, float moveSpeed, float turnSpd = 6f)
        {
            if (waypoints == null || waypoints.Length < 2) return;
            int n = waypoints.Length;
            _pts = new Vector3[n + 2];
            _pts[0] = waypoints[0] * 2f - waypoints[1];
            for (int i = 0; i < n; i++) _pts[i + 1] = waypoints[i];
            _pts[n + 1] = waypoints[n - 1] * 2f - waypoints[n - 2];
            _segments = n - 1;
            _u = 0f;
            speed = moveSpeed;
            turnSpeed = turnSpd;
            _phase = Random.Range(0f, 100f);
            _chaos = Random.Range(0.6f, 1.6f);
            _seedA = Random.Range(0f, 500f); _seedB = Random.Range(0f, 500f);
            _baseScale = transform.localScale;

            var creature = GetComponent<FishCreature>();
            var src = creature != null ? GalaxyRaidPaytable.ModelSource(creature.Def) : null;
            if (src != null) _style = src.Motion;
            _boss = creature != null && creature.IsBoss;

            // Give every character its own swim rhythm in the shader
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_SwimFreq")) _swimFreq = r.sharedMaterial.GetFloat("_SwimFreq");
                r.GetPropertyBlock(block);
                block.SetFloat("_SwimPhase", _phase);
                // bosses bend their bodies more so they flow instead of gliding stiffly
                if (_boss && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_SwimAmp"))
                    block.SetFloat("_SwimAmp", r.sharedMaterial.GetFloat("_SwimAmp") * 1.7f);
                r.SetPropertyBlock(block);
            }

            transform.position = waypoints[0];
            _lastPos = waypoints[0];
            _prevTangent = Derivative(0f).normalized;
            transform.rotation = TargetRotation(_prevTangent, 0f);
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // ---- speed rhythm ----
            float t = Time.time;
            float rhythm;
            switch (_style)
            {
                case SwimStyle.Jelly:  rhythm = 0.45f + 1.1f * _chaos * Mathf.Max(0f, Mathf.Sin(t * _swimFreq * _chaos + _phase)); break; // pushes on each pulse, each jelly at its own rate
                case SwimStyle.Fish:   rhythm = 1f + 0.3f * Mathf.Sin(t * 1.6f + _phase) + 0.15f * Mathf.Sin(t * 3.7f + _phase * 2f); break; // surge and glide
                case SwimStyle.Ray:    rhythm = 1f + 0.25f * Mathf.Sin(t * _swimFreq + _phase - 0.8f); break; // each flap pushes
                case SwimStyle.Whale:  rhythm = 1f + 0.22f * _chaos * Mathf.Sin(t * _swimFreq * _chaos + _phase - 0.6f); break;
                case SwimStyle.Crawl:  rhythm = 1f + 0.35f * Mathf.Sin(t * _swimFreq * 2f + _phase); break;   // each step pushes
                default:               rhythm = 1f + 0.08f * Mathf.Sin(t * 0.9f + _phase); break;
            }
            if (Wander > 0f)
            {
                // sudden darts: short bursts of speed, then a coast
                float burst = Mathf.Max(0f, Mathf.PerlinNoise(t * 1.3f + _seedA, _seedB) - 0.55f) * 4f;
                rhythm *= 1f + Wander * burst;
            }
            // Freeze (flag on only): fish swim at a fraction of their speed while it is active.
            if (GalaxyRaidFeatures.FishingGrounds && GameManager.Instance != null)
                rhythm *= GameManager.Instance.Skills.FishSpeedScale(t);
            float dist = speed * Mathf.Max(0.2f, rhythm) * dt;

            // ---- attack lunge: stop on the path, charge the screen, then pull back ----
            if (AttackLunge && !_lunged && _u / _segments >= lungeAt) { _lunged = true; _lungeT = 0f; }
            if (_lungeT >= 0f)
            {
                _lungeT += dt;
                dist = 0f;
                float total = LungeIn + LungeHold + LungeOut;
                float k = _lungeT < LungeIn ? Mathf.SmoothStep(0f, 1f, _lungeT / LungeIn)
                        : _lungeT < LungeIn + LungeHold ? 1f
                        : 1f - Mathf.SmoothStep(0f, 1f, (_lungeT - LungeIn - LungeHold) / LungeOut);
                var cam = Camera.main;
                Vector3 basePos = transform.position - _lungeOffset;
                Vector3 toward = cam != null ? (cam.transform.position - basePos) : Vector3.back * 20f;
                _lungeOffset = toward * (lungeReach * k);
                if (_lungeT >= LungeIn && _lungeT < LungeIn + LungeHold)
                    _lungeOffset += new Vector3(Mathf.Sin(t * 47f), Mathf.Sin(t * 53f + 1f), 0f) * 0.18f;   // shake while it roars at the player
                if (_lungeT >= total) { _lungeT = -1f; _lungeOffset = Vector3.zero; }
            }

            // ---- advance along the curve at constant world speed ----
            float dLen = Mathf.Max(0.01f, Derivative(_u).magnitude);
            _u += dist / dLen;
            if (_u >= _segments)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 pos = Point(_u);
            Vector3 tangent = Derivative(_u).normalized;

            // ---- rigid characters bob and tumble; upright figures and the kraken bob gently ----
            if (_style == SwimStyle.Rigid)
            {
                _bobOffset = new Vector3(0f, Mathf.Sin(t * 1.3f + _phase) * 0.35f, Mathf.Sin(t * 0.7f + _phase) * 0.4f);
                pos += _bobOffset;
            }
            else if (_style == SwimStyle.Upright || _style == SwimStyle.Tentacle)
                pos += new Vector3(0f, Mathf.Sin(t * 0.9f + _phase) * 0.45f, 0f);
            // ---- big fish and bosses sway side to side as they glide, like the golden fish in the reference video ----
            else if (_style == SwimStyle.Fish && (_boss || speed > 3.0f))
            {
                Vector3 side = Vector3.Cross(tangent, Vector3.forward).normalized;
                pos += side * Mathf.Sin(t * 1.8f + _phase) * (_boss ? 0.6f : 0.35f);
            }
            // ---- small characters drift off their route in smooth, random swerves ----
            if (Wander > 0f)
            {
                Vector3 side = Vector3.Cross(tangent, Vector3.forward).normalized;
                float n1 = (Mathf.PerlinNoise(t * 0.8f + _seedA, _seedB) - 0.5f) * 2f;
                float n2 = (Mathf.PerlinNoise(_seedA, t * 0.6f + _seedB) - 0.5f) * 2f;
                pos += side * n1 * 1.8f * Wander + Vector3.forward * n2 * 0.8f * Wander;
                // face the way it is actually moving, swerves included
                Vector3 moved = pos - _lastPos;
                if (moved.sqrMagnitude > 1e-6f) tangent = Vector3.Slerp(tangent, moved.normalized, 0.65f).normalized;
            }
            _lastPos = pos;

            // ---- bosses breathe: a slow swell of the whole body ----
            if (_boss && _lungeT < 0f)
                transform.localScale = _baseScale * (1f + 0.035f * Mathf.Sin(t * 1.5f + _phase));

            transform.position = pos + _lungeOffset;

            // ---- bank into turns ----
            float turnRate = Vector3.SignedAngle(_prevTangent, tangent, Vector3.forward) / dt; // deg/sec in screen plane
            _prevTangent = tangent;
            float targetBank = Mathf.Clamp(-turnRate * 0.35f, -maxBank, maxBank);
            _bank = Mathf.Lerp(_bank, targetBank, dt * 3f);

            transform.rotation = Quaternion.Slerp(transform.rotation, TargetRotation(tangent, _bank), dt * turnSpeed);
        }

        private Quaternion TargetRotation(Vector3 tangent, float bank)
        {
            // Crabs, upright figures and the kraken face the player while they travel (crabs walk sideways),
            // and every level boss turns to face the player during its attack lunge.
            if (Presents || _lungeT >= 0f)
            {
                var c = Camera.main;
                Vector3 toCam = c != null ? c.transform.position - transform.position : Vector3.back;
                toCam.y = 0f;
                if (toCam.sqrMagnitude < 0.001f) toCam = Vector3.back;
                toCam.Normalize();
                Vector3 flat = new Vector3(tangent.x, 0f, tangent.z).normalized;
                Vector3 face = _lungeT >= 0f || _style == SwimStyle.Crawl ? toCam : Vector3.Slerp(toCam, flat, 0.35f).normalized;
                Quaternion r = Quaternion.LookRotation(face, Vector3.up);
                float tt = Time.time;
                if (_style == SwimStyle.Crawl) r *= Quaternion.Euler(0f, Mathf.Sin(tt * _swimFreq * 2f + _phase) * 4f, Mathf.Sin(tt * _swimFreq + _phase) * 3f);
                else if (_style == SwimStyle.Upright) r *= Quaternion.Euler(Mathf.Sin(tt * 0.7f + _phase) * 4f, 0f, Mathf.Sin(tt * 0.9f + _phase) * 5f);
                else if (_style == SwimStyle.Tentacle) r *= Quaternion.Euler(0f, 0f, Mathf.Sin(tt * 0.5f + _phase) * 12f);
                return r;
            }
            Vector3 look = tangent;
            var cam = Camera.main;
            if (cam != null)
            {
                // angle slightly toward the viewer so the 3D body shows instead of a flat side profile
                Vector3 toCam = (cam.transform.position - transform.position);
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f) look = (tangent + toCam.normalized * faceCamera).normalized;
            }
            Quaternion rot = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(0f, 0f, bank);

            float t = Time.time;
            switch (_style)
            {
                case SwimStyle.Rigid:
                    rot *= Quaternion.Euler(Mathf.Sin(t * 0.8f + _phase) * 10f, Mathf.Sin(t * 0.6f + _phase) * 15f, Mathf.Sin(t * 1.1f + _phase) * 14f);
                    break;
                case SwimStyle.Fish:
                    // whole-body sway that goes with the tail beat
                    rot *= Quaternion.Euler(0f, Mathf.Sin(t * _swimFreq + _phase + 1.2f) * (_boss ? 3f : 6f), 0f);
                    break;
                case SwimStyle.Whale:
                    // a lazy, wide swing that changes from whale to whale
                    rot *= Quaternion.Euler(Mathf.Sin(t * _swimFreq * _chaos + _phase + 1.0f) * 5f * _chaos, Mathf.Sin(t * _swimFreq * 0.7f * _chaos + _phase) * 12f * _chaos, 0f);
                    break;
                case SwimStyle.Ray:
                    rot *= Quaternion.Euler(Mathf.Sin(t * _swimFreq + _phase + 1.0f) * 5f, 0f, 0f);
                    break;
                case SwimStyle.Jelly:
                    rot *= Quaternion.Euler(Mathf.Sin(t * 1.3f * _chaos + _phase) * 8f * _chaos, 0f, Mathf.Sin(t * 0.9f * _chaos + _phase) * 14f * _chaos);
                    break;
                case SwimStyle.Serpent:
                    rot *= Quaternion.Euler(Mathf.Sin(t * 1.1f + _phase) * 6f, Mathf.Sin(t * 1.4f + _phase) * 8f, 0f);
                    break;
            }
            if (_boss)
            {
                // a slow rolling flow through the whole body, so a boss never looks stiff
                rot *= Quaternion.Euler(Mathf.Sin(t * 0.8f + _phase) * 6f, Mathf.Sin(t * 0.55f + _phase * 1.3f) * 8f, Mathf.Sin(t * 0.7f + _phase * 0.7f) * 7f);
            }
            return rot;
        }

        // ---------------- Catmull-Rom ----------------

        private Vector3 Point(float u)
        {
            Seg(u, out var p0, out var p1, out var p2, out var p3, out float t);
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private Vector3 Derivative(float u)
        {
            Seg(u, out var p0, out var p1, out var p2, out var p3, out float t);
            float t2 = t * t;
            return 0.5f * ((-p0 + p2) + 2f * (2f * p0 - 5f * p1 + 4f * p2 - p3) * t + 3f * (-p0 + 3f * p1 - 3f * p2 + p3) * t2);
        }

        private void Seg(float u, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3, out float t)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, _segments - 1);
            t = u - i;
            p0 = _pts[i]; p1 = _pts[i + 1]; p2 = _pts[i + 2]; p3 = _pts[i + 3];
        }
    }
}
