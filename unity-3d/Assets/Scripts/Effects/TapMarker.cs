using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The gold target that appears wherever a player taps to shoot.
    /// Show(worldPos) is called for the local player's taps. ShowForPlayer(worldPos, seatColor) is the hook for
    /// other players' taps in multiplayer, tinted by their seat so everyone can tell whose shot is whose.
    /// Art: Resources/FX/TapTarget.png (owner-supplied).
    /// </summary>
    public static class TapMarker
    {
        private const float SizePx = 110f;      // on the 1920x1080 reference screen
        private const float Life = 0.45f;
        private static Canvas _canvas;
        private static Sprite _sprite;

        public static void Show(Vector3 worldPos) => Spawn(worldPos, Color.white, 1f);

        public static void ShowForPlayer(Vector3 worldPos, Color seatColor) => Spawn(worldPos, seatColor, 0.8f);

        private static void Spawn(Vector3 worldPos, Color tint, float scale)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) return;
            if (!Ensure()) return;

            var go = new GameObject("TapTarget", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(SizePx, SizePx) * scale;
            var canvasRt = (RectTransform)_canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out var local);
            rt.anchoredPosition = local + canvasRt.rect.size * 0.5f;
            var img = go.GetComponent<Image>();
            img.sprite = _sprite;
            img.color = tint;
            img.raycastTarget = false;
            _canvas.GetComponent<Runner>().StartCoroutine(Animate(rt, img, tint));
        }

        // Pops in big, snaps to size with a quarter turn, then fades out.
        private static IEnumerator Animate(RectTransform rt, Image img, Color tint)
        {
            float t = 0f;
            while (t < Life && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = t / Life;
                float pop = k < 0.25f ? Mathf.Lerp(1.6f, 0.95f, k / 0.25f) : Mathf.Lerp(0.95f, 1.05f, (k - 0.25f) / 0.75f);
                rt.localScale = Vector3.one * pop;
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(45f, 0f, Mathf.Clamp01(k / 0.3f)));
                var c = tint; c.a = tint.a * (k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f);
                img.color = c;
                yield return null;
            }
            if (rt != null) Object.Destroy(rt.gameObject);
        }

        private static bool Ensure()
        {
            if (_sprite == null)
            {
                var tex = Resources.Load<Texture2D>("FX/TapTarget");
                if (tex == null) return false;
                _sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            if (_canvas == null)
            {
                var go = new GameObject("TapMarkerCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(Runner));
                Object.DontDestroyOnLoad(go);
                _canvas = go.GetComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 35;   // above the fish and shots, under the HUD (40) and pop-ups
                var scaler = go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
            return true;
        }

        private class Runner : MonoBehaviour { }
    }
}
