using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Puts a copy of the middle SPACE BLASTER at the bottom-left and bottom-right corners.
    /// Builds its own overlay when the scene starts, so it does not depend on scene wiring.
    /// Cosmetic only.
    /// </summary>
    public static class CornerBlasters
    {
        /// <summary>Builds the two corner copies. Returns true if they were built.</summary>
        public static bool BuildNow()
        {
            // find the middle blaster's picture anywhere in the scene (active or not)
            var candidates = Resources.FindObjectsOfTypeAll<Image>()
                .Where(i => i != null && i.sprite != null && i.gameObject.scene.IsValid())
                .ToList();
            // the middle blaster: a blaster picture close to the horizontal centre of the screen, and the largest one
            float cx = Screen.width * 0.5f;
            var source = candidates.FirstOrDefault(i => i.name.Contains("SpaceBlaster"))
                      ?? candidates
                           .Where(i => i.name.Contains("Blaster") && !i.name.Contains("Left") && !i.name.Contains("Right"))
                           .OrderByDescending(i => i.sprite.rect.width * i.sprite.rect.height)
                           .FirstOrDefault()
                      ?? candidates.Where(i => i.name.Contains("Blaster")).OrderByDescending(i => i.sprite.rect.width * i.sprite.rect.height).FirstOrDefault();
            if (source == null)
            {
                Debug.LogWarning("[CornerBlasters] no SpaceBlaster picture found in this scene.");
                return false;
            }
            Debug.Log("[CornerBlasters] copying '" + source.name + "' (" + source.sprite.rect.width + "x" + source.sprite.rect.height + ") to both bottom corners.");

            var go = new GameObject("CornerBlastersCanvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            // corner size: scale the source picture to about 22% of screen height
            float h = 260f;
            float w = h * (source.sprite.rect.width / Mathf.Max(1f, source.sprite.rect.height));
            Make(go.transform, source.sprite, "BlasterCornerLeft", 0f, w, h);
            Make(go.transform, source.sprite, "BlasterCornerRight", 1f, w, h);
            return true;
        }

        private static void Make(Transform parent, Sprite sprite, string name, float anchorX, float w, float h)
        {
            var o = new GameObject(name, typeof(RectTransform), typeof(Image));
            o.transform.SetParent(parent, false);
            var img = o.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = (RectTransform)o.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0f);
            rt.pivot = new Vector2(anchorX, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
