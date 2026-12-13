using Card;
using Card.Posture;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UGUI = UnityEngine.UI;

namespace Room.UI
{
    public class DuelDisplay : MonoBehaviour
    {
        private const int pageSize = 3;
        private const int width = 408;
        private static readonly Color32 background = new(23, 29, 36, 237);
        private static readonly Color32 surface = new(41, 51, 62, 255);
        private static readonly Color32 accent = new(255, 211, 138, 255);
        private static readonly Color32 muted = new(188, 204, 220, 255);
        private static readonly Dictionary<PostureType, string> postureNames = new();
        private static DuelDisplay instance;
        private Phase previousPhase;

        private readonly List<string> logs = new();
        private readonly List<string> discards = new();
        private readonly TextMeshProUGUI[] plans = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] entries = new TextMeshProUGUI[pageSize];
        private TMP_FontAsset font;
        private RectTransform panel, preview, history, controls, notice;
        private TextMeshProUGUI turn, posture, title, feedback, pageLabel, toggle, logTab, discardTab;
        private bool collapsed;
        private bool showingDiscards;
        private int page;
        private float hideFeedbackAt;
        private float nextRefresh;

        public static bool IsPointerOverControls => instance != null && instance.panel.gameObject.activeInHierarchy &&
            (RectTransformUtility.RectangleContainsScreenPoint(instance.toggle.rectTransform, Input.mousePosition) ||
             !instance.collapsed && RectTransformUtility.RectangleContainsScreenPoint(instance.controls, Input.mousePosition));

        public static void Create()
        {
            if (instance != null) return;

            GameObject display = new("Duel Display", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = display.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;
            UGUI.CanvasScaler scaler = display.AddComponent<UGUI.CanvasScaler>();
            scaler.uiScaleMode = UGUI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            display.AddComponent<UGUI.GraphicRaycaster>();
            instance = display.AddComponent<DuelDisplay>();
        }

        private void Awake()
        {
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
            panel = Rect(transform, "Duel", 12, 12, width, 444);
            RectTransform header = Panel(panel, "Turn", 0, 0, width, 70, background);
            Panel(header, "Accent", 0, 0, 4, 70, accent);
            turn = Label(header, 16, 4, 338, 32, 21, accent);
            posture = Label(header, 16, 35, 378, 28, 18, Color.white);
            toggle = Button(header, "Fold", 358, 4, 46, "▲", () =>
            {
                collapsed = !collapsed;
                nextRefresh = 0;
            });

            preview = Panel(panel, "Strategy", 0, 76, width, 184, background);
            title = Label(preview, 14, 1, 380, 30, 17, muted);
            for (int i = 0; i < plans.Length; i++)
            {
                RectTransform row = Panel(preview, $"Slot {i + 1}", 6, 32 + i * 50, width - 12, 46, surface);
                Label(row, 6, 0, 32, 46, 20, accent).text = $"0{i + 1}";
                plans[i] = Label(row, 44, 0, width - 66, 46, 17, Color.white);
            }

            history = Panel(panel, "History", 0, 266, width, 178, background);
            controls = Rect(history, "Controls", 4, 4, width - 8, 36);
            logTab = Button(controls, "Log", 0, 0, 98, "전투 기록", () => ShowPage(false, 0));
            discardTab = Button(controls, "Discards", 102, 0, 148, "상대 공개 사용패", () => ShowPage(true, 0));
            Button(controls, "Older", 254, 0, 40, "◀", () => ShowPage(showingDiscards, page + 1));
            pageLabel = Label(controls, 294, 0, 66, 36, 16, muted);
            pageLabel.alignment = TextAlignmentOptions.Center;
            Button(controls, "Newer", 360, 0, 40, "▶", () => ShowPage(showingDiscards, page - 1));
            for (int i = 0; i < entries.Length; i++)
                entries[i] = Label(history, 14, 42 + i * 44, width - 28, 44, 17, Color.white);

            notice = Panel(transform, "Feedback", 0, 142, 644, 50, background);
            notice.anchorMin = notice.anchorMax = notice.pivot = new Vector2(0.5f, 1);
            feedback = Label(notice, 10, 0, 624, 50, 20, accent);
            feedback.alignment = TextAlignmentOptions.Center;
            notice.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            ShowPage(false, 0);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            if (Time.unscaledTime >= hideFeedbackAt) notice.gameObject.SetActive(false);

            PlayerController player = PlayerController.Instance;
            OpponentController opponent = OpponentController.Instance;
            Phase phase = PhaseManager.CurrentPhase;
            if (player == null || opponent == null || phase == Phase.PreGame) return;

            if (phase == Phase.GameOver && previousPhase != phase)
            {
                collapsed = false;
                ShowPage(false, 0);
            }
            previousPhase = phase;
            panel.gameObject.SetActive(true);
            float aspect = (float)Screen.width / Mathf.Max(Screen.height, 1);
            panel.localScale = Vector3.one * Mathf.Clamp(Mathf.Min(aspect / 1.7f, 1.8f / aspect), 0.72f, 1f);
            bool showPlans = !collapsed && (phase == Phase.StrategyPlan || phase == Phase.Duel);
            toggle.text = collapsed ? "▼" : "▲";
            preview.gameObject.SetActive(showPlans);
            history.gameObject.SetActive(!collapsed);
            history.anchoredPosition = new Vector2(0, showPlans ? -266 : -76);
            turn.text = $"{PhaseManager.TurnCount}턴   {GetTurn(player, opponent, phase)}";
            posture.text = $"나   {PostureName(player.PostureCtrl.CurrentPosture)}     │     상대   {PostureName(opponent.PostureCtrl.CurrentPosture)}";
            if (showPlans) UpdatePlans(player, phase);
        }

        private string GetTurn(PlayerController player, OpponentController opponent, Phase phase)
        {
            if (phase == Phase.GameOver) return "결투 종료";
            if (player.PostureCtrl.IsPostureChanging) return "내 자세 선택";
            if (opponent.PostureCtrl.IsPostureChanging) return "상대 자세 선택 중";
            if (phase == Phase.StrategyPlan)
                return player.IsReadyPlanCard ? "구상 완료   상대 대기 중" : "전략 구상";

            string actor = DuelManager.ActionToken == player.SelfUserType ? "내 차례" : "상대 차례";
            return phase == Phase.Duel ? $"{DuelManager.StrategyPlanOrder + 1}합   {actor}" : "개시";
        }

        private void UpdatePlans(PlayerController player, Phase phase)
        {
            bool planning = phase == Phase.StrategyPlan;
            title.text = planning ? "예상 자세   공개 및 공격 성공 기준" : "내 구상 카드   적용 중인 효과";
            PostureType current = player.PostureCtrl.CurrentPosture;
            PostureType start = current;
            CardData previous = null;
            CardData previousEffect = null;
            for (int i = 0; i < plans.Length; i++)
            {
                PlanCard card = player.GetCard(i);
                if (!planning)
                {
                    plans[i].text = DescribeDeployment(card, current, i == DuelManager.StrategyPlanOrder);
                    continue;
                }

                CardData data = card == null ? null : card.CardData;
                StrategyPreview path = new(data, start, previous);
                string description = data == null ? "<color=#BDCDDE>카드를 놓아 주세요</color>" :
                    DescribePath(data, previous, path, start, current);
                if (data != null && previousEffect != null)
                {
                    if (previousEffect.ThisCardCode == CardData.CardCode.Johnhoot)
                        description += "   <color=#98E7D2>◆ 무효화 불가 • 피해 +1</color>";
                    else if (previousEffect.ThisCardCode == CardData.CardCode.Shulschel)
                        description += "   <color=#98E7D2>찌르기 +2</color>";
                    else if (previousEffect.ThisCardCode == CardData.CardCode.Aufschtraechen)
                        description += "   <color=#FFD38A>무효화 실패 시 비활성</color>";
                }

                plans[i].text = description;
                previousEffect = !path.CanOpen ? null : path.CopyPostures == start ? previous : data;
                start = path.Ending;
                previous = data;
            }
        }

        private string DescribePath(CardData data, CardData previous, StrategyPreview path, PostureType start, PostureType current)
        {
            string name = data.name;
            if (!path.CanOpen)
                return $"{name}   <color=#FFAA95>공개 불가 • {PostureName(data.RequiredPosture)} 필요</color>\n꺾기 → {PostureName(path.Ending)}";

            if (data.ThisCardCode == CardData.CardCode.Dupliaren)
            {
                if (path.CopyPostures == PostureType.None) name += "   복사 불가";
                else name += path.CopyPostures == start ? $"   {previous.name} 복사" : $"   {PostureName(path.CopyPostures)}에서 복사";
            }
            else
            {
                if (path.Opening != start) name += "   <color=#FFD38A>자세 선택 필요</color>";
                if (!data.CanOpen(current)) name += "   <color=#FFAA95>현재 불가</color>";
            }

            return $"{name}\n<color=#98E7D2>{PostureName(path.Opening)} → {PostureName(path.Ending)}</color>";
        }

        private string DescribeDeployment(PlanCard card, PostureType posture, bool active)
        {
            if (card == null) return string.Empty;
            string name = card.CurrentDeployment == CardDeployment.Placed && card.CardData != null ? card.CardData.name : CardName(card);
            string effects = string.Empty;
            if (card.Disabled) effects += " <color=#FFAA95>⊗ 비활성</color>";
            if (card.Invalidated) effects += " <color=#FFAA95>⊗ 무효</color>";
            if (!card.CanInvalidate || card.ResistedInvalidation) effects += " <color=#98E7D2>◆ 무효화 불가</color>";
            if (!card.CanTurn) effects += " <color=#FFD38A>↳ 꺾기 불가</color>";
            if (card.DamageBuff > 0) effects += $" <color=#98E7D2>피해 +{card.DamageBuff}</color>";
            if (card.DamageDebuff > 0 && card.State.Code != CardData.CardCode.Jonhau)
                effects += $" <color=#FFAA95>피해 -{card.DamageDebuff}</color>";
            if (card.StabBuff > 0) effects += $" <color=#98E7D2>찌르기 +{card.StabBuff}</color>";
            if (active && card.CurrentDeployment == CardDeployment.Placed && card.CardData != null &&
                !card.Disabled && !card.CanOpen(posture))
                effects += $" <color=#FFAA95>공개 불가 • {PostureName(card.CardData.RequiredPosture)} 필요</color>";

            return $"{(active ? "<color=#FFD38A>▶</color> " : "")}{name}{effects}";
        }

        public static void Feedback(string text)
        {
            if (instance == null) return;

            instance.feedback.text = text;
            instance.hideFeedbackAt = Time.unscaledTime + 2.5f;
            instance.notice.gameObject.SetActive(true);
        }

        public static void Log(string text)
        {
            if (instance == null || string.IsNullOrEmpty(text)) return;

            string label = $"{PhaseManager.TurnCount}턴";
            if (PhaseManager.CurrentPhase == Phase.Duel)
                label += $" {DuelManager.StrategyPlanOrder + 1}합";
            instance.logs.Add($"<color=#FFD38A>{label}</color>   {text}");
            if (!instance.showingDiscards) instance.ShowPage(false, 0);
        }

        public static bool IsPublicCard(CardState card)
        {
            return card != null && card.Deployment == CardDeployment.Opened &&
                card.Code.HasValue && card.Code != CardData.CardCode.OchsAttack;
        }

        public static string CardName(PlanCard card)
        {
            if (card == null) return "비공개 카드";
            if (card.CurrentDeployment == CardDeployment.Turned) return "꺾은 카드";
            if (!IsPublicCard(card.State) || card.CardData == null) return "비공개 카드";
            return card.CardData.name;
        }

        public static void RecordDiscard(PlanCard card)
        {
            // 복사 카드와 공격 옥스는 사용패에 들어가지 않는다. 뒷면 카드는 이름을 기록하지 않는다.
            if (instance == null || card == null || !(card.OwnerFieldCtrl is OpponentController) ||
                card.CurrentStrategyPlan == null || card.CurrentStrategyPlan.FirstPlacedPlanCard != card ||
                !IsPublicCard(card.State) || card.CardData == null) return;

            instance.discards.Add($"<color=#FFD38A>{PhaseManager.TurnCount}턴</color>   {CardName(card)}");
            if (instance.showingDiscards) instance.ShowPage(true, 0);
        }

        public static void ClearDiscards()
        {
            if (instance == null) return;

            instance.discards.Clear();
            if (instance.showingDiscards) instance.ShowPage(true, 0);
        }

        private void ShowPage(bool showDiscards, int index)
        {
            showingDiscards = showDiscards;
            List<string> items = showDiscards ? discards : logs;
            int count = Mathf.Max(1, Mathf.CeilToInt((float)items.Count / pageSize));
            page = Mathf.Clamp(index, 0, count - 1);
            pageLabel.text = $"{count - page}/{count}";
            logTab.color = showDiscards ? muted : accent;
            discardTab.color = showDiscards ? accent : muted;

            int end = items.Count - page * pageSize;
            int start = Mathf.Max(0, end - pageSize);
            for (int i = 0; i < entries.Length; i++)
                entries[i].text = start + i < end ? items[start + i] : string.Empty;
            if (end == 0)
                entries[0].text = showDiscards ? "공개된 상대 사용패가 없습니다." : "첫 합이 시작되면 기록이 표시됩니다.";
        }

        public static string PostureName(PostureType posture)
        {
            if (posture == StrategyPreview.All) return "모든 자세";
            if (postureNames.TryGetValue(posture, out string name)) return name;

            List<string> names = new(4);
            if (posture.HasFlag(PostureType.VomTag)) names.Add("폼탁");
            if (posture.HasFlag(PostureType.Pflug)) names.Add("플루크");
            if (posture.HasFlag(PostureType.Ochs)) names.Add("옥스");
            if (posture.HasFlag(PostureType.Alber)) names.Add("알버");
            postureNames[posture] = string.Join("/", names);
            return postureNames[posture];
        }

        private RectTransform Rect(Transform parent, string name, int x, int y, int w, int h)
        {
            GameObject obj = new(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private RectTransform Panel(Transform parent, string name, int x, int y, int w, int h, Color color)
        {
            RectTransform rect = Rect(parent, name, x, y, w, h);
            UGUI.Image image = rect.gameObject.AddComponent<UGUI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private TextMeshProUGUI Label(Transform parent, int x, int y, int w, int h, int size, Color color)
        {
            TextMeshProUGUI label = Rect(parent, "Text", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.color = color;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = size;
            label.enableWordWrapping = true;
            return label;
        }

        private TextMeshProUGUI Button(Transform parent, string name, int x, int y, int w, string text, UnityAction action)
        {
            RectTransform rect = Panel(parent, name, x, y, w, 36, surface);
            UGUI.Button button = rect.gameObject.AddComponent<UGUI.Button>();
            button.targetGraphic = rect.GetComponent<UGUI.Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(action);
            TextMeshProUGUI label = Label(rect, 0, 0, w, 36, 17, accent);
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }
    }
}
