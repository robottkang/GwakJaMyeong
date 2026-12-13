using Card;
using Swordcraft;
using Card.Posture;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UGUI = UnityEngine.UI;

namespace Room.UI
{
    public class DuelDisplay : MonoBehaviour
    {
        [Header("Duel")]
        [SerializeField]
        private RectTransform panel, preview, history, notice;
        [SerializeField]
        private TextMeshProUGUI turn, posture, title, feedback, pageLabel, toggle;
        [SerializeField]
        private TextMeshProUGUI[] plans, entries;
        [SerializeField]
        private UGUI.Button fold, logTab, discardTab, older, newer;

        [Header("Postures")]
        [SerializeField]
        private RectTransform postureRow;
        [SerializeField]
        private UGUI.Button vomTag, pflug, ochs, alber;

        private static readonly Dictionary<PostureType, string> postureNames = new();
        private DuelSnapshot state;
        private PlayerController player;
        private OpponentController opponent;
        private Dictionary<string, CardData> cards;

        private readonly List<string> logs = new();
        private readonly List<string> discards = new();
        private readonly Dictionary<PostureType, UGUI.Button> postures = new();
        private TextMeshProUGUI logLabel, discardLabel;
        private Color accent, muted;
        private Vector2 historyPosition;
        private Vector3 panelScale;
        private bool collapsed;
        private bool showingDiscards;
        private int page;
        private float hideFeedbackAt;
        private float nextRefresh;

        public void Initialize(PlayerController player, OpponentController opponent, Dictionary<string, CardData> cards)
        {
            this.player = player;
            this.opponent = opponent;
            this.cards = cards;
            panelScale = panel.localScale;
            historyPosition = history.anchoredPosition;

            logLabel = logTab.GetComponentInChildren<TextMeshProUGUI>(true);
            discardLabel = discardTab.GetComponentInChildren<TextMeshProUGUI>(true);
            accent = logLabel.color;
            muted = discardLabel.color;
            fold.onClick.AddListener(() =>
            {
                collapsed = !collapsed;
                nextRefresh = 0;
            });
            logTab.onClick.AddListener(() => ShowPage(false, 0));
            discardTab.onClick.AddListener(() => ShowPage(true, 0));
            older.onClick.AddListener(() => ShowPage(showingDiscards, page + 1));
            newer.onClick.AddListener(() => ShowPage(showingDiscards, page - 1));
            BindPosture(vomTag, PostureType.VomTag);
            BindPosture(pflug, PostureType.Pflug);
            BindPosture(ochs, PostureType.Ochs);
            BindPosture(alber, PostureType.Alber);

            notice.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            postureRow.gameObject.SetActive(false);
            ShowPage(false, 0);
        }

        private void BindPosture(UGUI.Button button, PostureType posture)
        {
            postures.Add(posture, button);
            button.onClick.AddListener(() => player.PostureCtrl.Choose(posture));
        }

        private void ShowPostures()
        {
            bool visible = false;
            foreach (var pair in postures)
            {
                bool selectable = player.PostureCtrl.CanChoose(pair.Key);
                pair.Value.gameObject.SetActive(selectable);
                visible |= selectable;
            }
            postureRow.gameObject.SetActive(visible);
        }

        public void Show(DuelSnapshot snapshot)
        {
            if (snapshot.phase == "GameOver") collapsed = false;
            state = snapshot;
            ShowPostures();
            logs.Clear();
            foreach (string line in state.log)
                logs.Add(line.Replace(state.seat + "P", "나").Replace((3 - state.seat) + "P", "상대"));

            discards.Clear();
            foreach (string code in snapshot.opponent.discards)
                if (!string.IsNullOrEmpty(code) && cards.TryGetValue(code, out CardData data))
                    discards.Add(data.DisplayName);
            ShowPage(showingDiscards, 0);
            nextRefresh = 0;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            if (Time.unscaledTime >= hideFeedbackAt) notice.gameObject.SetActive(false);
            if (state == null) return;
            string phase = state.phase;
            panel.gameObject.SetActive(true);
            float aspect = (float)Screen.width / Mathf.Max(Screen.height, 1);
            panel.localScale = panelScale * Mathf.Clamp(Mathf.Min(aspect / 1.7f, 1.8f / aspect), 0.72f, 1f);
            bool showPlans = !collapsed && (phase == "StrategyPlan" || phase == "Duel");
            toggle.text = collapsed ? "▼" : "▲";
            preview.gameObject.SetActive(showPlans);
            history.gameObject.SetActive(!collapsed);
            history.anchoredPosition = showPlans ? historyPosition : new Vector2(historyPosition.x, preview.anchoredPosition.y);
            turn.text = $"{state.turn}턴   {GetTurn()}";
            posture.text = $"나   {PostureName(player.PostureCtrl.CurrentPosture)}     │     상대   {PostureName(opponent.PostureCtrl.CurrentPosture)}";
            if (showPlans) UpdatePlans(phase);
        }

        private string GetTurn()
        {
            if (state.phase == "GameOver") return "결투 종료";
            if (state.request == "Posture")
            {
                return state.reason switch
                {
                    "Turn" => "꺾기 • 자세 선택",
                    "Finish" => "공격 후 자세 선택",
                    "Effect" => "효과 • 자세 선택",
                    _ => "첫 자세 선택"
                };
            }
            if (state.phase == "StrategyPlan")
                return state.self.confirmed ? "구상 완료   상대 대기 중" : "전략 구상";

            string actor = state.request == "Deploy" ? (state.canTurn ? "공개 또는 꺾기" : "공개만 가능") : "상대 선택 중";
            return state.phase == "Duel" ? $"{state.slot + 1}합   {actor}" : "상대 자세 선택 중";
        }

        private void UpdatePlans(string phase)
        {
            bool planning = phase == "StrategyPlan";
            title.text = planning ? "예상 자세   공개 및 공격 성공 기준" : "내 구상 카드   적용 중인 효과";
            if (planning && player.CanPlan && player.GetCard(0) == null && player.GetCard(1) == null && player.GetCard(2) == null)
                title.text = "손패 클릭으로 순서대로 배치 • 드래그로 칸 선택";
            PostureType current = player.PostureCtrl.CurrentPosture;
            PostureType start = current;
            CardData previous = null;
            CardData previousEffect = null;
            for (int i = 0; i < plans.Length; i++)
            {
                PlanCard card = player.GetCard(i);
                if (!planning)
                {
                    plans[i].text = DescribeDeployment(card, current, i == state.slot);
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
            string name = data.DisplayName;
            if (!path.CanOpen)
                return $"{name}   <color=#FFAA95>공개 불가 • {PostureName(data.RequiredPosture)} 필요</color>\n꺾기 → {PostureName(path.Ending)}";

            if (data.ThisCardCode == CardData.CardCode.Dupliaren)
            {
                if (path.CopyPostures == PostureType.None) name += "   복사 불가";
                else name += path.CopyPostures == start ? $"   {previous.DisplayName} 복사" : $"   {PostureName(path.CopyPostures)}에서 복사";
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
            string name = CardName(card);
            string effects = string.Empty;
            if (card.Disabled) effects += " <color=#FFAA95>⊗ 비활성</color>";
            if (card.Invalidated) effects += " <color=#FFAA95>⊗ 무효</color>";
            if (card.Protected) effects += " <color=#98E7D2>◆ 무효화 불가</color>";
            if (!card.CanTurn) effects += " <color=#FFD38A>↳ 꺾기 불가</color>";
            if (card.DamageBuff > 0) effects += $" <color=#98E7D2>피해 +{card.DamageBuff}</color>";
            if (card.DamageDebuff > 0 && card.CardData?.ThisCardCode != CardData.CardCode.Jonhau)
                effects += $" <color=#FFAA95>피해 -{card.DamageDebuff}</color>";
            if (card.StabBuff > 0) effects += $" <color=#98E7D2>찌르기 +{card.StabBuff}</color>";
            if (active && card.CurrentDeployment == CardDeployment.Placed && card.CardData != null &&
                !card.Disabled && !card.CanOpen(posture))
                effects += $" <color=#FFAA95>공개 불가 • {PostureName(card.CardData.RequiredPosture)} 필요</color>";

            return $"{(active ? "<color=#FFD38A>▶</color> " : "")}{name}{effects}";
        }

        public void Status(string text)
        {
            feedback.text = text;
            hideFeedbackAt = float.PositiveInfinity;
            notice.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void Feedback(string text)
        {
            feedback.text = text;
            hideFeedbackAt = Time.unscaledTime + 3f;
            notice.gameObject.SetActive(true);
        }

        private static string CardName(PlanCard card)
        {
            if (card.CardData == null) return "비공개 카드";
            if (card.CurrentDeployment == CardDeployment.Turned && card.CardData.ThisCardCode != CardData.CardCode.OchsAttack)
                return "꺾은 카드";
            return card.CardData.DisplayName;
        }

        private void ShowPage(bool showDiscards, int index)
        {
            showingDiscards = showDiscards;
            List<string> items = showDiscards ? discards : logs;
            int pageSize = entries.Length;
            int count = Mathf.Max(1, Mathf.CeilToInt((float)items.Count / pageSize));
            page = Mathf.Clamp(index, 0, count - 1);
            pageLabel.text = $"{count - page}/{count}";
            logLabel.color = showDiscards ? muted : accent;
            discardLabel.color = showDiscards ? accent : muted;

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
    }
}
