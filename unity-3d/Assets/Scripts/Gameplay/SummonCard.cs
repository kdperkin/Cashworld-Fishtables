using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// A red "SUMMON x1" card in a bubble that floats across the screen every so often (reference video 2).
    /// Tap it to call a boss in, with a gold screen flash. It only spawns a character to shoot at:
    /// it pays nothing itself, and what a shot wins is still decided by the game (the server when signed in).
    /// </summary>
    public class SummonCard : MonoBehaviour
    {
        private const float EverySeconds = 75f;
        private const float CrossSeconds = 14f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<FishSpawner>() == null) return;
            var go = new GameObject("SummonCardLoop");
            go.AddComponent<SummonCardLoop>();
        }

        private class SummonCardLoop : MonoBehaviour
        {
            private IEnumerator Start()
            {
                yield return new WaitForSeconds(30f);
                while (true)
                {
                    Spawn();
                    yield return new WaitForSeconds(EverySeconds);
                }
            }
        }

        private static void Spawn()
        {
            var go = new GameObject("SummonCard");
            go.AddComponent<SummonCard>();
        }

        private Vector3 _from, _to;
        private float _t;
        private bool _used;
        private Transform _visual;

        private void Start()
        {
            float y = Random.Range(0.45f, 0.75f);
            bool ltr = Random.value < 0.5f;
            _from = GalaxyFx.ViewportToLane(ltr ? -0.05f : 1.05f, y);
            _to = GalaxyFx.ViewportToLane(ltr ? 1.05f : -0.05f, y + Random.Range(-0.1f, 0.1f));
            transform.position = _from;

            // bubble + red card + label, all made in code
            var bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bubble.GetComponent<Collider>());
            bubble.transform.SetParent(transform, false);
            bubble.transform.localScale = Vector3.one * 2.4f;
            bubble.GetComponent<Renderer>().sharedMaterial = GalaxyFx.GlowMaterial(new Color(0.6f, 0.85f, 1f), 1.5f, 0.25f);

            var card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(card.GetComponent<Collider>());
            card.transform.SetParent(transform, false);
            card.transform.localScale = new Vector3(1.1f, 1.4f, 0.12f);
            card.GetComponent<Renderer>().sharedMaterial = GalaxyFx.GlowMaterial(new Color(0.85f, 0.1f, 0.12f), 2f);
            _visual = card.transform;

            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, -1.6f, 0f);
            label.fontSize = 5f;
            label.alignment = TextAlignmentOptions.Center;
            CasinoText.Apply(label, "SUMMON x1", CasinoText.Style.Tag, new Color(1f, 0.85f, 0.4f));

            var col = gameObject.AddComponent<SphereCollider>();   // tap target
            col.radius = 1.4f;
        }

        private void Update()
        {
            _t += Time.deltaTime / CrossSeconds;
            transform.position = Vector3.Lerp(_from, _to, _t) + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.3f;
            if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
            if (_visual != null) _visual.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f) * 25f, 0f);
            if (_t >= 1f) Destroy(gameObject);

            // tap / click on the card
            var pointer = Pointer.current;
            if (!_used && pointer != null && pointer.press.wasPressedThisFrame && Camera.main != null)
            {
                var ray = Camera.main.ScreenPointToRay(pointer.position.ReadValue());
                if (GetComponent<Collider>().Raycast(ray, out _, 500f)) Use();
            }
        }

        private void Use()
        {
            _used = true;
            ArcadeFx.GoldScreenFlash(0.8f);
            GalaxyFx.CoinBurst(transform.position, 16);
            FishShooter.Audio.SoundManager.Instance?.PlayImported("Treasure/Treasure_Unlock");
            FishShooter.Audio.SoundManager.Instance?.Say("Bonus_Round");
            RaidBanner.Warn("BOSS SUMMONED", new Color(1f, 0.8f, 0.3f));
            FishSpawner.Instance?.SpawnBoss();
            Destroy(gameObject, 0.05f);
        }
    }
}
