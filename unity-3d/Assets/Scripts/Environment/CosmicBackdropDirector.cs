using System.Collections;
using System.Collections.Generic;
using FishShooter.Gameplay;
using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// Five cosmic-ocean backgrounds. Each one is a set of water and nebula colours for the CosmicOceanSky shader
    /// plus its own planets (child objects of the theme). Every time a new level boss swims in, the scene cross-fades
    /// to the next background, and also after a set time on screen so long sessions keep changing.
    /// Each theme can carry a painted Meshy backdrop shown on the CosmicPanorama screen behind the planets.
    /// Built by CashWorld > Build Cosmic Backdrops.
    /// </summary>
    public class CosmicBackdropDirector : MonoBehaviour
    {
        [System.Serializable]
        public class Theme
        {
            public string name;
            public Transform planets;
            [Tooltip("Painted backdrop (from Meshy) for the far distance. Optional.")] public Texture2D painting;
            public Color top, mid, deep, nebulaA, nebulaB, nebulaC, rays, fog, ambientSky, ambientEquator, ambientGround;
            [Range(0, 3)] public float nebula = 1.3f, stars = 1f;
            [Range(0, 2)] public float rayStrength = 0.8f, caustics = 0.7f;
        }

        public List<Theme> themes = new List<Theme>();
        public Material skyMaterial;
        public CosmicPanorama panorama;
        [Tooltip("Hyperspace tunnel played during the change. Optional.")] public CosmicWarp warp;
        [Tooltip("The background jumps to the next one on this steady clock, all game long, boss fights included.")]
        public float switchEveryMinutes = 1f;
        [Tooltip("A boss arriving also jumps the background, unless a jump happened less than this many seconds ago.")]
        public float bossJumpMinGapSeconds = 30f;
        [Tooltip("Seconds for the whole jump from one background to the next.")] public float blendSeconds = 3.6f;
        public int startTheme;

        public int Current { get; private set; }
        public static CosmicBackdropDirector Instance { get; private set; }

        private Material _sky;
        private FishCreature _lastBoss;
        private Coroutine _blend;
        private float _lastSwitch;

        private void Awake() { Instance = this; }

        private void Start()
        {
            if (skyMaterial != null)
            {
                _sky = new Material(skyMaterial) { name = skyMaterial.name + " (runtime)" };  // the saved material never changes
                RenderSettings.skybox = _sky;
            }
            Show(Mathf.Clamp(startTheme, 0, Mathf.Max(0, themes.Count - 1)));
        }

        private void Update()
        {
            // steady cycle that never stops (characters and bosses keep moving in front of it)
            if (switchEveryMinutes > 0f && Time.time - _lastSwitch > switchEveryMinutes * 60f) Next();
            // a new boss gives an extra jump, but never right after another one
            var boss = FishSpawner.FindAliveLevelBoss();
            if (boss != null && boss != _lastBoss && Time.time - _lastSwitch > bossJumpMinGapSeconds) Next();
            _lastBoss = boss;
        }

        /// <summary>Blend to the next background.</summary>
        public void Next() { if (themes.Count > 0) BlendTo((Current + 1) % themes.Count); }

        public void BlendTo(int index)
        {
            if (index == Current || index < 0 || index >= themes.Count) return;
            if (_blend != null) return;   // finish the jump in progress first
            _lastSwitch = Time.time;
            _blend = StartCoroutine(Blend(Current, index));
        }

        /// <summary>Switch instantly (also used by the editor preview).</summary>
        public void Show(int index)
        {
            if (themes.Count == 0) return;
            Current = index;
            for (int i = 0; i < themes.Count; i++) SetPlanets(themes[i], i == index ? 1f : 0f, 1f);
            ApplySky(themes[index], themes[index], 1f, _sky != null ? _sky : skyMaterial);
            if (panorama != null) { panorama.gameObject.SetActive(themes[index].painting != null); panorama.Show(themes[index].painting); }
        }

        private IEnumerator Blend(int from, int to)
        {
            var a = themes[from]; var b = themes[to];
            Current = to;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.1f, blendSeconds));
                // the tunnel builds, peaks in the middle, then fades; the worlds swap while it is strongest
                if (warp != null) warp.SetIntensity(Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.6f));
                float s = warp != null ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.62f, t)) : t * t * (3f - 2f * t);
                ApplySky(a, b, s, _sky);
                SetPlanets(a, 1f - s, 1f + s * 0.15f);       // old planets fade back into the deep
                SetPlanets(b, s, 0.85f + s * 0.15f);         // new planets grow into view
                if (panorama != null && (a.painting != null || b.painting != null))
                {
                    panorama.gameObject.SetActive(true);
                    panorama.Blend(a.painting != null ? a.painting : Texture2D.blackTexture, b.painting != null ? b.painting : Texture2D.blackTexture, s);
                }
                yield return null;
            }
            if (warp != null) warp.SetIntensity(0f);
            _blend = null;
        }

        private static void SetPlanets(Theme th, float fade, float scale)
        {
            if (th.planets == null) return;
            th.planets.gameObject.SetActive(fade > 0.001f);
            th.planets.localScale = Vector3.one * scale;
            foreach (var p in th.planets.GetComponentsInChildren<CosmicPlanet>(true)) p.SetFade(fade);
            foreach (var d in th.planets.GetComponentsInChildren<FloatingDecor>(true)) d.SetFade(fade);
        }

        private static void ApplySky(Theme a, Theme b, float s, Material m)
        {
            if (m != null)
            {
                m.SetColor("_Top", Color.Lerp(a.top, b.top, s));
                m.SetColor("_Mid", Color.Lerp(a.mid, b.mid, s));
                m.SetColor("_Deep", Color.Lerp(a.deep, b.deep, s));
                m.SetColor("_NebulaA", Color.Lerp(a.nebulaA, b.nebulaA, s));
                m.SetColor("_NebulaB", Color.Lerp(a.nebulaB, b.nebulaB, s));
                m.SetColor("_NebulaC", Color.Lerp(a.nebulaC, b.nebulaC, s));
                m.SetColor("_RayColor", Color.Lerp(a.rays, b.rays, s));
                m.SetFloat("_Nebula", Mathf.Lerp(a.nebula, b.nebula, s));
                m.SetFloat("_Stars", Mathf.Lerp(a.stars, b.stars, s));
                m.SetFloat("_Rays", Mathf.Lerp(a.rayStrength, b.rayStrength, s));
                m.SetFloat("_Caustics", Mathf.Lerp(a.caustics, b.caustics, s));
            }
            RenderSettings.fogColor = Color.Lerp(a.fog, b.fog, s);
            RenderSettings.ambientSkyColor = Color.Lerp(a.ambientSky, b.ambientSky, s);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.ambientEquator, b.ambientEquator, s);
            RenderSettings.ambientGroundColor = Color.Lerp(a.ambientGround, b.ambientGround, s);
        }
    }
}
