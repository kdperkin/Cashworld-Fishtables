#if UNITY_EDITOR
using FishShooter.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Builds the cosmic-ocean backgrounds (six) and their planets into the open scene.
    /// Menu: CashWorld > Build Cosmic Backdrops.  Preview: CashWorld > Preview Backdrop 1..5.
    /// The game blends to the next background each time a level boss arrives.
    /// </summary>
    public static class CosmicBackdropBuilder
    {
        const string Folder = "Assets/Art/Background";

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        [MenuItem("CashWorld/Build Cosmic Backdrops")]
        public static void Build()
        {
            CosmicOceanBuilder.Build();   // sky material + bubbles
            var planetMat = Mat("CosmicPlanet.mat", "CashWorld/CosmicPlanet");
            var ringMat = Mat("CosmicRing.mat", "CashWorld/CosmicRing");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/CosmicOceanSky.mat");

            var old = GameObject.Find("CosmicBackdrop");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("CosmicBackdrop");
            var env = GameObject.Find("Environment_SpaceUnderwater");
            if (env != null) root.transform.SetParent(env.transform, false);
            var dir = root.AddComponent<CosmicBackdropDirector>();
            dir.skyMaterial = sky;

            // 1. Sapphire Abyss - the original look: violet surface, a gold ringed giant and a blue moon
            var t = Theme(dir, root, "1 Sapphire Abyss",
                "#5A1F94", "#0A2A6B", "#01040F", "#F24DF2", "#FFB847", "#40BFFF", "#8CCBFF", "#0A1A42",
                "#5C4D9E", "#1F3D80", "#080D24", 1.3f, 1f, 0.8f, 0.7f);
            Planet(t, planetMat, ringMat, "Gold Giant", new Vector3(82, 46, 95), 20, CosmicPlanet.Style.Gas,
                "#5A2E12", "#D9893A", "#FFE2A8", "#FFC27A", 1.2f, 2.2f, 0.28f, "#0A2A6B", true, "#F2D49B", "#A3784A");
            Planet(t, planetMat, ringMat, "Blue Moon", new Vector3(-66, 30, 85), 12, CosmicPlanet.Style.Rocky,
                "#0D2A5C", "#3D7FD9", "#CFE6FF", "#8FD0FF", 4.4f, 4f, 0.3f, "#0A2A6B");
            Planet(t, planetMat, ringMat, "Far Pink Moon", new Vector3(-26, 50, 120), 5, CosmicPlanet.Style.Ice,
                "#6B2A6B", "#D98FD9", "#FFE0FF", "#FFB0FF", 7.7f, 6f, 0.42f, "#0A2A6B");

            // 2. Emerald Nebula Reef - teal water, green and cyan nebulas, a big ocean world rising from below
            t = Theme(dir, root, "2 Emerald Nebula Reef",
                "#147A6B", "#063F4D", "#010B0F", "#33FFB2", "#B2FF4D", "#33D9FF", "#9CFFE0", "#06303A",
                "#3D9E8C", "#145C66", "#04141A", 1.4f, 1.1f, 0.9f, 0.9f);
            Planet(t, planetMat, ringMat, "Ocean World", new Vector3(-78, 44, 100), 26, CosmicPlanet.Style.Rocky,
                "#04306B", "#0E8C7A", "#7AE07A", "#7AFFE0", 2.3f, 1.8f, 0.3f, "#063F4D");
            Planet(t, planetMat, ringMat, "Coral Moon", new Vector3(65, 44, 90), 11, CosmicPlanet.Style.Rocky,
                "#6B1F3D", "#E0607A", "#FFC2B0", "#FF9EB8", 5.1f, 5f, 0.3f, "#063F4D");
            Planet(t, planetMat, ringMat, "Jade Gas Giant", new Vector3(34, 56, 125), 16, CosmicPlanet.Style.Gas,
                "#0D4D33", "#3DB27A", "#D9FFCF", "#B2FFD9", 8.2f, 3f, 0.42f, "#063F4D", true, "#BFFFE0", "#5C9E85");

            // 3. Crimson Inferno Trench - magenta and red water, fire nebulas, a lava world and a ringed violet giant
            t = Theme(dir, root, "3 Crimson Inferno Trench",
                "#8C1A4D", "#3D0A2E", "#0A0108", "#FF4D33", "#FFB21A", "#E633FF", "#FFB28C", "#2E0A1F",
                "#9E3D5C", "#5C1433", "#1A0510", 1.5f, 0.9f, 0.6f, 0.5f);
            Planet(t, planetMat, ringMat, "Lava World", new Vector3(58, 32, 92), 30, CosmicPlanet.Style.Lava,
                "#140504", "#4D1A0D", "#FF7A1A", "#FF5A1F", 3.3f, 2.5f, 0.22f, "#3D0A2E");
            Planet(t, planetMat, ringMat, "Violet Giant", new Vector3(-63, 46, 110), 22, CosmicPlanet.Style.Gas,
                "#2E0A4D", "#8C33B2", "#FFB2F2", "#FF8CE0", 6.6f, 2f, 0.32f, "#3D0A2E", true, "#FFC2E0", "#8C4D80");
            Planet(t, planetMat, ringMat, "Ember Moon", new Vector3(-20, 24, 80), 6, CosmicPlanet.Style.Lava,
                "#1A0805", "#5C2410", "#FFB23D", "#FF8C3D", 9.1f, 6f, 0.25f, "#3D0A2E");

            // 4. Golden Jackpot Deep - royal navy water, gold nebulas, a huge golden ringed planet and two moons
            t = Theme(dir, root, "4 Golden Jackpot Deep",
                "#2E2A8C", "#0A1440", "#02030D", "#FFD233", "#FF9E1A", "#B24DFF", "#FFE08C", "#0A1233",
                "#7A6BB2", "#24336B", "#0A0A1F", 1.6f, 1.3f, 0.9f, 0.8f);
            Planet(t, planetMat, ringMat, "Jackpot Giant", new Vector3(-84, 50, 100), 22, CosmicPlanet.Style.Gas,
                "#5C3D05", "#E0A81F", "#FFF0B2", "#FFE07A", 1.9f, 1.6f, 0.24f, "#0A1440", true, "#FFE699", "#B2862E");
            Planet(t, planetMat, ringMat, "Silver Moon", new Vector3(60, 50, 95), 10, CosmicPlanet.Style.Ice,
                "#4D5466", "#B2BCCF", "#FFFFFF", "#DDE8FF", 5.6f, 5f, 0.28f, "#0A1440");
            Planet(t, planetMat, ringMat, "Emerald Moon", new Vector3(73, 22, 85), 7, CosmicPlanet.Style.Rocky,
                "#053D24", "#1FB26B", "#C2FFD9", "#7AFFB2", 7.3f, 6f, 0.28f, "#0A1440");

            // 5. Arctic Aurora Depths - icy cyan water, aurora green and purple nebulas, an ice world and a pale giant
            t = Theme(dir, root, "5 Arctic Aurora Depths",
                "#2E6B9E", "#0A2E5C", "#020814", "#4DFF99", "#B266FF", "#66E0FF", "#D9F5FF", "#0A2440",
                "#8CB8D9", "#2E5C85", "#0A1426", 1.4f, 1.2f, 1.0f, 1.0f);
            Planet(t, planetMat, ringMat, "Ice World", new Vector3(78, 44, 95), 20, CosmicPlanet.Style.Ice,
                "#3D7AB2", "#B2E0FF", "#FFFFFF", "#CFF2FF", 2.8f, 2f, 0.26f, "#0A2E5C");
            Planet(t, planetMat, ringMat, "Pale Giant", new Vector3(-82, 52, 115), 20, CosmicPlanet.Style.Gas,
                "#334D8C", "#8CA8E0", "#E0EEFF", "#B2D9FF", 4.9f, 1.6f, 0.34f, "#0A2E5C", true, "#E0F0FF", "#7A99C2");
            Planet(t, planetMat, ringMat, "Aurora Moon", new Vector3(-31, 26, 82), 8, CosmicPlanet.Style.Rocky,
                "#1F144D", "#5C3DB2", "#B2FFE0", "#99FFCC", 8.8f, 5f, 0.28f, "#0A2E5C");

            // 6. Atlantis Sunken City - turquoise water, golden palace (painted), faint planets glimmering through the surface
            t = Theme(dir, root, "6 Atlantis Sunken City",
                "#2E9EB2", "#0A4D66", "#021419", "#4DE0FF", "#FFD27A", "#7AFFE0", "#CFF8FF", "#0A3D4D",
                "#8CD9E0", "#2E7A8C", "#081F26", 1.0f, 0.7f, 1.1f, 1.1f);
            Planet(t, planetMat, ringMat, "Pearl Moon", new Vector3(-80, 50, 110), 14, CosmicPlanet.Style.Ice,
                "#7AA8B2", "#E0F5F5", "#FFFFFF", "#CFFFFF", 3.9f, 3f, 0.45f, "#0A4D66");
            Planet(t, planetMat, ringMat, "Turquoise Giant", new Vector3(-40, 58, 130), 10, CosmicPlanet.Style.Gas,
                "#0D5C66", "#3DC2CF", "#E0FFF5", "#99FFFF", 6.1f, 2f, 0.5f, "#0A4D66", true, "#E0FFF5", "#7AB2B2");

            // 7. Galaxy Raid Nebula - the dashboard design's world: violet nebula, floating crystal rocks, far-off creatures
            t = Theme(dir, root, "7 Galaxy Raid Nebula",
                "#5A2EA8", "#1F1A66", "#05030F", "#D94DFF", "#4DB8FF", "#8C4DFF", "#B8D9FF", "#120D33",
                "#7A66C2", "#33307A", "#0A0820", 1.2f, 1.2f, 0.5f, 0.35f);
            const string R = Folder + "/Raid/";
            Decor(t, R + "Rock_1.png", new Vector3(-50, -2, 26), 5.2f, FloatingDecor.Motion.Float, 0, 0, 1.6f, 3f, 1, 0.12f);
            Decor(t, R + "Rock_4.png", new Vector3(-60, 24, 44), 4.6f, FloatingDecor.Motion.Float, 0, 0, 1.2f, -4f, 1, 0.2f);
            Decor(t, R + "Rock_2.png", new Vector3(50, 22, 40), 5.6f, FloatingDecor.Motion.Float, 0, 0, 1.4f, 5f, 1, 0.18f);
            Decor(t, R + "Rock_3.png", new Vector3(52, -6, 26), 5.6f, FloatingDecor.Motion.Float, 0, 0, 1.8f, -3f, 1, 0.12f);
            Decor(t, R + "Rock_5.png", new Vector3(22, 30, 64), 3.2f, FloatingDecor.Motion.Float, 0, 0, 1.0f, 6f, 1, 0.3f);
            Decor(t, R + "Rock_3.png", new Vector3(-28, -12, 58), 2.6f, FloatingDecor.Motion.Float, 0, 0, 1.0f, 4f, 1, 0.3f);
            Decor(t, R + "Creature_dragon.png", new Vector3(30, 30, 95), 4.6f, FloatingDecor.Motion.Swim, -2.6f, 130f, 2.5f, 0f, -1, 0.35f);
            Decor(t, R + "Creature_angler.png", new Vector3(-20, 8, 82), 2.0f, FloatingDecor.Motion.Swim, -1.8f, 110f, 1.5f, 0f, -1, 0.35f);
            Decor(t, R + "Creature_school.png", new Vector3(-60, -2, 66), 1.8f, FloatingDecor.Motion.Swim, 4.5f, 100f, 1.2f, 0f, 1, 0.3f);
            Decor(t, R + "Creature_jellyfish.png", new Vector3(-40, 0, 72), 2.2f, FloatingDecor.Motion.Rise, 1.1f, 60f, 2.5f, 0f, 1, 0.25f);
            Decor(t, R + "Creature_jellyfish.png", new Vector3(46, -20, 88), 1.4f, FloatingDecor.Motion.Rise, 0.8f, 60f, 2f, 0f, 1, 0.38f);

            // Painted Meshy backdrops on a curved screen far behind the planets
            var panMat = Mat("CosmicPanorama.mat", "CashWorld/CosmicPanorama");
            panMat.SetFloat("_Strength", 0.68f);   // a backdrop, not the show: kept softer than the characters
            panMat.SetFloat("_CenterDim", 0.45f);
            panMat.SetFloat("_Depth", 3.5f);
            panMat.SetFloat("_Glow", 0.45f);
            panMat.SetFloat("_Ripple", 0.0012f);   // lightly wavy, same on every background
            var pan = new GameObject("Painted Backdrop");
            pan.transform.SetParent(root.transform, false);
            var cam = Camera.main;
            pan.transform.position = cam != null ? new Vector3(cam.transform.position.x, cam.transform.position.y, cam.transform.position.z) : new Vector3(0, 0, -22);
            pan.AddComponent<MeshFilter>();
            pan.AddComponent<MeshRenderer>().sharedMaterial = panMat;
            var pr = pan.GetComponent<MeshRenderer>();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false;
            dir.panorama = pan.AddComponent<CosmicPanorama>();
            dir.panorama.sway = 1.5f;   // slow, light drift
            for (int i = 0; i < dir.themes.Count; i++)
                dir.themes[i].painting = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/Meshy/Backdrop_{i + 1}.png");

            // Hyperspace tunnel for the jump between backgrounds: a big screen between the backdrop and the characters
            var warpMat = Mat("WarpTunnel.mat", "CashWorld/WarpTunnel");
            var warpGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            warpGo.name = "Portal Warp";
            Object.DestroyImmediate(warpGo.GetComponent<Collider>());
            warpGo.transform.SetParent(root.transform, false);
            var camPos = cam != null ? cam.transform.position : new Vector3(0, 0, -22);
            warpGo.transform.position = camPos + Vector3.forward * 62f;
            warpGo.transform.localScale = new Vector3(150f, 84f, 1f);
            var wr = warpGo.GetComponent<MeshRenderer>();
            wr.sharedMaterial = warpMat; wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; wr.receiveShadows = false;
            dir.warp = warpGo.AddComponent<CosmicWarp>();

            dir.startTheme = 6;    // open on the Galaxy Raid Nebula (the dashboard design's world)
            dir.Show(dir.startTheme);
            EditorSceneManager.MarkSceneDirty(root.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CashWorld] Built 5 cosmic backdrops with planets. They change each time a level boss arrives.");
        }

        [MenuItem("CashWorld/Preview Backdrop/1 Sapphire Abyss")] static void P1() => Preview(0);
        [MenuItem("CashWorld/Preview Backdrop/2 Emerald Nebula Reef")] static void P2() => Preview(1);
        [MenuItem("CashWorld/Preview Backdrop/3 Crimson Inferno Trench")] static void P3() => Preview(2);
        [MenuItem("CashWorld/Preview Backdrop/4 Golden Jackpot Deep")] static void P4() => Preview(3);
        [MenuItem("CashWorld/Preview Backdrop/5 Arctic Aurora Depths")] static void P5() => Preview(4);
        [MenuItem("CashWorld/Preview Backdrop/6 Atlantis Sunken City")] static void P6() => Preview(5);
        [MenuItem("CashWorld/Preview Backdrop/7 Galaxy Raid Nebula")] static void P7() => Preview(6);
        [MenuItem("CashWorld/Preview Backdrop/Jump To Next (Play mode)")] static void JumpNext()
        {
            var d = Object.FindAnyObjectByType<CosmicBackdropDirector>();
            if (d != null && Application.isPlaying) d.Next(); else Debug.LogWarning("Press Play first.");
        }

        public static void Preview(int i)
        {
            var d = Object.FindAnyObjectByType<CosmicBackdropDirector>();
            if (d == null) { Debug.LogWarning("Run CashWorld > Build Cosmic Backdrops first."); return; }
            d.Show(i);
            SceneView.RepaintAll();
        }

        static void Decor(CosmicBackdropDirector.Theme th, string sprite, Vector3 pos, float scale, FloatingDecor.Motion motion,
            float speed, float range, float bob, float tumble, int artFaces, float haze)
        {
            var g = new GameObject(System.IO.Path.GetFileNameWithoutExtension(sprite));
            g.transform.SetParent(th.planets, false);
            g.transform.localPosition = pos;
            g.transform.localScale = Vector3.one * scale;
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(sprite);
            sr.sortingOrder = 0;                      // drawn after the painted backdrop (lower orders draw first and get covered)
            var d = g.AddComponent<FloatingDecor>();
            d.motion = motion; d.speed = speed; d.range = range; d.bob = bob; d.tumble = tumble; d.artFaces = artFaces;
            d.haze = haze; d.hazeColor = th.mid;
        }

        static Material DecorMaterial()
        {
            string path = Folder + "/DecorSprite.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, path); }
            return m;
        }

        static Material Mat(string file, string shader)
        {
            string path = Folder + "/" + file;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.enableInstancing = false;
            return m;
        }

        static CosmicBackdropDirector.Theme Theme(CosmicBackdropDirector d, GameObject root, string name,
            string top, string mid, string deep, string na, string nb, string nc, string rays, string fog,
            string amSky, string amEq, string amGround, float nebula, float stars, float rayStrength, float caustics)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root.transform, false);
            var th = new CosmicBackdropDirector.Theme
            {
                name = name, planets = g.transform,
                top = C(top), mid = C(mid), deep = C(deep), nebulaA = C(na), nebulaB = C(nb), nebulaC = C(nc), rays = C(rays),
                fog = C(fog), ambientSky = C(amSky), ambientEquator = C(amEq), ambientGround = C(amGround),
                nebula = nebula, stars = stars, rayStrength = rayStrength, caustics = caustics
            };
            d.themes.Add(th);
            return th;
        }

        static void Planet(CosmicBackdropDirector.Theme th, Material pm, Material rm, string name, Vector3 pos, float size,
            CosmicPlanet.Style style, string a, string b, string c, string atmo, float seed, float spin, float haze, string hazeColor,
            bool ring = false, string ringA = "#FFFFFF", string ringB = "#888888")
        {
            var g = new GameObject(name);
            g.transform.SetParent(th.planets, false);
            g.transform.localPosition = pos;
            g.transform.localScale = Vector3.one * size;
            g.SetActive(false);   // configure before OnEnable builds the parts
            var p = g.AddComponent<CosmicPlanet>();
            p.planetMaterial = pm; p.ringMaterial = rm; p.style = style;
            p.colorA = C(a); p.colorB = C(b); p.colorC = C(c); p.atmosphere = C(atmo);
            p.seed = seed; p.spin = spin; p.haze = haze; p.hazeColor = C(hazeColor);
            p.ring = ring; p.ringA = C(ringA); p.ringB = C(ringB);
            p.ringTilt = new Vector3(14f + seed % 3f * 3f, seed * 13f % 30f, 10f + seed * 5f % 12f);   // close to edge-on, like Saturn
            g.SetActive(true);
        }
    }
}
#endif
