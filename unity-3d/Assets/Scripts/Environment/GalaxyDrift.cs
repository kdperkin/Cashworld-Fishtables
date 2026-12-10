using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// Slowly pans and breathes the galaxy backdrop so the characters look like they are swimming through space.
    /// It only shows a window of the image and sways that window back and forth, so the picture never repeats or shows a seam.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class GalaxyDrift : MonoBehaviour
    {
        [Tooltip("How much of the image is visible (1 = whole image).")]
        [SerializeField] private Vector2 window = new Vector2(0.78f, 0.44f);
        [Tooltip("Seconds for one full sway across the image.")]
        [SerializeField] private float swayPeriod = 90f;
        [SerializeField] private float breatheAmount = 0.03f;
        [SerializeField] private float breatheSpeed = 0.12f;

        private Material _mat;

        private void Start()
        {
            _mat = GetComponent<Renderer>().material; // runtime copy, so the saved material is never changed
        }

        private void Update()
        {
            if (_mat == null) return;
            float t = Time.time * (Mathf.PI * 2f / Mathf.Max(1f, swayPeriod));
            float zoom = 1f - Mathf.Abs(Mathf.Sin(Time.time * breatheSpeed)) * breatheAmount;
            Vector2 scale = window * zoom;
            Vector2 room = Vector2.one - scale;
            // Smooth figure-eight pan inside the image.
            Vector2 offset = new Vector2(room.x * (0.5f + 0.5f * Mathf.Sin(t)), room.y * (0.5f + 0.5f * Mathf.Sin(t * 0.5f + 1.3f)));
            _mat.SetTextureScale("_BaseMap", scale);
            _mat.SetTextureOffset("_BaseMap", offset);
        }
    }
}
