using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FishShooter.Gameplay;

namespace FishShooter.UI
{
    /// <summary>
    /// Skill buttons (Freeze, Laser, Bomb) with cooldowns, and the fishing-ground picker.
    /// Built at runtime, so no scene edit is needed. Only exists while GalaxyRaidFeatures.FishingGrounds is on.
    /// Laser and Bomb show as locked until GalaxyRaidFeatures.ServerSkillsReady is on.
    /// </summary>
    public sealed class GalaxyRaidSkillBar : MonoBehaviour
    {
        private static readonly GalaxySkill[] Skills = { GalaxySkill.Freeze, GalaxySkill.Laser, GalaxySkill.Bomb };
        private static readonly string[] SkillNames = { "FREEZE", "LASER", "BOMB" };

        private readonly Button[] _skillButtons = new Button[3];
        private readonly TextMeshProUGUI[] _skillLabels = new TextMeshProUGUI[3];
        private readonly Button[] _groundButtons = new Button[FishingGroundCount];
        private const int FishingGroundCount = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!GalaxyRaidFeatures.FishingGrounds) return;
            if (FindAnyObjectByType<GalaxyRaidSkillBar>() != null) return;
            new GameObject("GalaxyRaidSkillBar").AddComponent<GalaxyRaidSkillBar>();
        }

        private void Awake()
        {
            var canvasGo = new GameObject("GalaxyRaidCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30; // above the HUD panel (sortingOrder 20)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            BuildGroundRow(canvasGo.transform);
            BuildSkillRow(canvasGo.transform);
        }

        private void BuildGroundRow(Transform parent)
        {
            var row = MakeRow(parent, "GroundRow", new Vector2(0.5f, 1f), new Vector2(0, -120), 840, 90);
            for (int i = 0; i < FishingGroundCount; i++)
            {
                var g = GalaxyRaidGrounds.All[i];
                string id = g.Id;
                _groundButtons[i] = MakeButton(row, i, FishingGroundCount, g.Name.ToUpperInvariant(), () =>
                {
                    GameManager.Instance?.TrySetGround(id);
                });
            }
        }

        private void BuildSkillRow(Transform parent)
        {
            // a column down the right edge (like the reference game), clear of the middle cannon
            var go = new GameObject("SkillColumn", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var row = go.GetComponent<RectTransform>();
            row.anchorMin = row.anchorMax = new Vector2(1f, 0.5f);
            row.pivot = new Vector2(1f, 0.5f);
            row.anchoredPosition = new Vector2(-20f, 40f);
            row.sizeDelta = new Vector2(250f, 3 * 120f);
            for (int i = 0; i < Skills.Length; i++)
            {
                int idx = i;
                _skillButtons[i] = MakeButton(row, i, Skills.Length, SkillNames[i], () => Use(idx), vertical: true);
                _skillLabels[i] = _skillButtons[i].GetComponentInChildren<TextMeshProUGUI>();
            }
        }

        private static RectTransform MakeRow(Transform parent, string name, Vector2 anchor, Vector2 pos, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, anchor.y > 0.5f ? 1f : 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        private static Button MakeButton(RectTransform row, int index, int count, string label, UnityEngine.Events.UnityAction onClick, bool vertical = false)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(row, false);
            var rt = go.GetComponent<RectTransform>();
            float slot = 1f / count;
            if (vertical)
            {
                int k = count - 1 - index;   // first button on top
                rt.anchorMin = new Vector2(0f, k * slot + 0.04f);
                rt.anchorMax = new Vector2(1f, (k + 1) * slot - 0.04f);
            }
            else
            {
                rt.anchorMin = new Vector2(index * slot + 0.01f, 0f);
                rt.anchorMax = new Vector2((index + 1) * slot - 0.01f, 1f);
            }
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            // gold-rimmed blue arcade button (reference style)
            var img = go.GetComponent<Image>();
            img.color = new Color(1f, 0.8f, 0.35f, 0.95f);
            var face = new GameObject("Face", typeof(RectTransform), typeof(Image));
            face.transform.SetParent(go.transform, false);
            var frt = face.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(4, 4); frt.offsetMax = new Vector2(-4, -4);
            var fimg = face.GetComponent<Image>();
            fimg.color = new Color(0.08f, 0.22f, 0.5f, 0.95f);
            fimg.raycastTarget = false;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var tr = textGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 34;
            tmp.color = Color.white;
            return btn;
        }

        private void Use(int skillIndex)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.Skills.TryUse(Skills[skillIndex], Time.time);
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            float now = Time.time;
            for (int i = 0; i < Skills.Length; i++)
            {
                var skill = Skills[i];
                bool locked = skill != GalaxySkill.Freeze && !GalaxyRaidFeatures.ServerSkillsReady;
                float left = gm.Skills.Remaining(skill, now);
                bool ready = !locked && left <= 0f && !(skill != GalaxySkill.Freeze && gm.Skills.Armed.HasValue);

                _skillButtons[i].interactable = ready;
                if (_skillLabels[i] != null)
                {
                    int cost = GalaxyRaidSkills.CostMultiple(skill);
                    string name = cost > 0 ? SkillNames[i] + " " + cost + "x" : SkillNames[i];
                    _skillLabels[i].text = locked ? name + "\nLOCKED"
                        : left > 0f ? name + "\n" + Mathf.CeilToInt(left) + "s"
                        : name + "\nREADY";
                }
            }
        }
    }
}
