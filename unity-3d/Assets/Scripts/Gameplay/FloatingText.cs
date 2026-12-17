using UnityEngine;
using TMPro;

namespace FishShooter.Gameplay
{
    public class FloatingText : MonoBehaviour
    {
        private TextMeshPro _textMesh;
        private float _lifetime = 1.2f;
        private float _timer = 0f;
        private Vector3 _velocity;
        private Color _initialColor;

        private void Awake()
        {
            _textMesh = GetComponent<TextMeshPro>();
            if (_textMesh == null)
            {
                _textMesh = gameObject.AddComponent<TextMeshPro>();
                _textMesh.alignment = TextAlignmentOptions.Center;
                _textMesh.fontSize = 8;
                _textMesh.fontStyle = FontStyles.Bold;
            }
        }

        public void Setup(string text, Color color, float size = 8f)
        {
            if (_textMesh == null) Awake();
            CasinoText.Apply(_textMesh, text, CasinoText.Style.Win);   // money won is always gold
            _textMesh.fontSize = size * 1.15f;
            _initialColor = Color.white;
            _velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(2.0f, 3.5f), Random.Range(-0.2f, 0.2f));
            _timer = 0f;

            // Make sure it faces the main camera
            if (Camera.main != null)
            {
                transform.rotation = Camera.main.transform.rotation;
            }
        }

        private void Update()
        {
            _timer += Time.deltaTime;
            transform.position += _velocity * Time.deltaTime;
            _velocity = Vector3.Lerp(_velocity, Vector3.up * 0.8f, Time.deltaTime * 3f);

            float t = _timer / _lifetime;
            float scale = Mathf.Lerp(1.2f, 0.8f, t);
            transform.localScale = Vector3.one * scale;

            Color c = _initialColor;
            c.a = Mathf.Clamp01(1f - (t * t));
            _textMesh.color = c;

            if (Camera.main != null)
            {
                transform.rotation = Camera.main.transform.rotation;
            }

            if (_timer >= _lifetime)
            {
                Destroy(gameObject);
            }
        }

        public static void Spawn(Vector3 worldPos, string text, Color color, float size = 8f)
        {
            var go = new GameObject("FloatingText");
            go.transform.position = worldPos;
            var ft = go.AddComponent<FloatingText>();
            ft.Setup(text, color, size);
        }
    }
}
