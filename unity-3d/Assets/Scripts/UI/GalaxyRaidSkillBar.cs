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
            var row = MakeRow(parent, "SkillRow", new Vector2(0.5f, 0f), new Vector2(0, 260), 840, 150);
            for (int i = 0; i < Skills.Length; i++)
            {
                int idx = i;
                _skillButtons[i] = MakeButton(row, i, Skills.Length, SkillNames[i], () => Use(idx));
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

        private static Button MakeButton(RectTransform row, int index, int count, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(row, false);
            var rt = go.GetComponent<RectTransform>();
            float slot = 1f / count;
            rt.anchorMin = new Vector2(index * slot + 0.01f, 0f);
            rt.anchorMax = new Vector2((index + 1) * slot - 0.01f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.color = new Color(0.12f, 0.1f, 0.2f, 0.92f);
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
