using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// CashWorld layer standard (owner's 6-layer stack, used by every game):
    ///   6 Player interface - 5 Cannons and explosions - 4 Animated fish and bosses
    ///   3 Water and lighting - 2 Coral and scenery - 1 Ocean background
    /// What pops is the contrast between layers: the back (1-2) is pushed down and hazed, the characters (4) get a
    /// dark backing so they read against anything, and only the action (5) glows. Cosmetic only.
    /// Turn it all off with LayerStyle.Enabled = false.
    /// </summary>
    public static class LayerStyle
    {
        public static bool Enabled = true;

        // Layers 1-2: things far behind the fish lane fade into the water colour (atmospheric depth).
        // The camera sits about 17 units from the fish lane, so haze starts past the fish.
        private const float HazeStart = 26f, HazeEnd = 75f;

        // Layer 5: only light brighter than this glows, so explosions, beams and wins bloom but fish bodies stay crisp.
        private const float GlowThreshold = 1.05f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
            if (!Enabled) return;
            if (Object.FindAnyObjectByType<PlayerCannon>() == null) return;   // fish-table scene only

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = HazeStart;
            RenderSettings.fogEndDistance = HazeEnd;

            foreach (var vol in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                var p = vol.profile;
                if (p == null) continue;
                if (p.TryGet(out Bloom bloom) && bloom.threshold.value < GlowThreshold)
                {
                    bloom.threshold.Override(GlowThreshold);
                    bloom.intensity.Override(Mathf.Max(bloom.intensity.value, 1.6f));
                }
                if (p.TryGet(out ChromaticAberration ca)) ca.intensity.Override(0f);     // keeps character edges sharp
                if (p.TryGet(out Vignette vig)) vig.intensity.Override(Mathf.Max(vig.intensity.value, 0.38f));   // frames the play area
            }
        }
    }

    /// <summary>
    /// Layer 4: a soft dark backing just behind every character, slightly below it, so it stands off the scenery
    /// and the bright background instead of blending in. Large and boss characters get the gold aura instead.
    /// </summary>
    public class FishBacking : MonoBehaviour
    {
        private static Sprite _sprite;
        private Transform _shade;
        private float _size;

        public static void Attach(FishCreature fish)
        {
            if (!LayerStyle.Enabled || fish == null || fish.GetComponent<FishBacking>() != null) return;
            var d = fish.Def;
            if (d != null && (d.Tier == CharacterTier.Large || d.Tier == CharacterTier.Boss)) return;
            var b = fish.gameObject.AddComponent<FishBacking>();
            b._size = Mathf.Max(1.2f, fish.Radius * 2.3f);
            b.Build();
        }

        private void Build()
        {
            if (_sprite == null)
            {
                var t = ArcadeFx.Radial(128, new Color(0.01f, 0.02f, 0.07f, 0.5f), new Color(0.01f, 0.02f, 0.07f, 0f), 1.6f);
                _sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
            }
            var go = new GameObject("DepthBacking");
            _shade = go.transform;
            _shade.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _sprite;
            sr.sortingOrder = -6;
        }

        private void LateUpdate()
        {
            if (_shade == null) return;
            var cam = Camera.main;
            if (cam != null)
            {
                _shade.rotation = cam.transform.rotation;
                // behind the character and a touch lower, like a cast shadow in the water
                _shade.position = transform.position + cam.transform.forward * 1.2f - cam.transform.up * (_size * 0.08f);
            }
            float inv = 1f / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
            _shade.localScale = Vector3.one * _size * inv;
        }
    }
}
