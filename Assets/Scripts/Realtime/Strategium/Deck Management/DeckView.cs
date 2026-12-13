using System;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using System.Collections.Generic;
using System.Linq;
using Card;
using Card.Posture;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Strategium
{
    public partial class DeckManager
    {
        private static readonly Color ink = new Color32(22, 30, 39, 255);
        private static readonly Color slate = new Color32(49, 66, 82, 255);
        private static readonly Color accent = new Color32(29, 109, 102, 255);
        private static readonly Color gold = new Color32(238, 200, 135, 255);
        private static readonly Color pale = new Color32(211, 222, 228, 255);
        private TMP_FontAsset font;
        private GameObject board, dialog;
        private CanvasGroup panel;
        private TMP_Text count, hint, prompt, pageNumber, status, selection, emptyList;
        private Button copyCode, enter, save, previous, next, clear, profile;
        private readonly Button[] bots = new Button[3];
        private readonly Button[] rows = new Button[6];
        private Button[] editButtons;
        private readonly Dictionary<CardGenerator, TMP_Text> counters = new();
        private readonly List<Button> types = new();
        private readonly List<Button> postures = new();
        private bool? attack;
        private PostureType posture;

        private RectTransform Box(Transform parent, string title, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            Place(rect, x, y, width, height);
            return rect;
        }

        private void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private RectTransform Stage(Transform canvas)
        {
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            RectTransform stage = Box(canvas, "Deck Layout", 0, 0, 1440, 810);
            stage.anchorMin = stage.anchorMax = stage.pivot = Vector2.one * 0.5f;
            return stage;
        }

        private TMP_Text Label(Transform parent, string text, float x, float y, float width, float height,
            int size = 21, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            TMP_Text label = Box(parent, "Label", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = size;
            label.alignment = align;
            label.color = pale;
            label.richText = false;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            return label;
        }

        private Button Control(Transform parent, string text, int x, int y, int width, UnityAction action,
            Color? color = null, Button existing = null)
        {
            const int height = 42;
            Button button = existing;
            if (button == null)
            {
                RectTransform rect = Box(parent, text, x, y, width, height);
                Image background = rect.gameObject.AddComponent<Image>();
                button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                Label(rect, text, 6, 0, width - 12, height, 20, TextAlignmentOptions.Center);
            }
            else
            {
                button.transform.SetParent(parent, false);
                Place((RectTransform)button.transform, x, y, width, height);
                button.image.sprite = null;
                button.image.type = Image.Type.Simple;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>();
                Place(label.rectTransform, 4, 0, width - 8, height);
                label.font = font;
                label.fontSize = 20;
                label.enableAutoSizing = true;
                label.fontSizeMin = 14;
                label.fontSizeMax = 20;
                label.margin = Vector4.zero;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.text = text;
            }
            button.image.color = color ?? slate;
            button.colors = ColorBlock.defaultColorBlock;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(action);
            var colors = button.colors;
            colors.highlightedColor = new Color(1.28f, 1.28f, 1.28f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.32f);
            button.colors = colors;
            return button;
        }

        private void BuildView()
        {
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
            Transform canvas = inventory.GetComponentInParent<Canvas>().transform;
            var backdrop = canvas.Find("Background").GetComponent<Image>();
            backdrop.sprite = null;
            backdrop.color = ink;
            RectTransform table = Stage(canvas);
            GridLayoutGroup catalog = canvas.Find("Card Table").GetComponent<GridLayoutGroup>();
            ConfigureGrid(table, catalog, 126, 414, 7, 137, 199, 48, 12);
            ConfigureGrid(table, inventory.GetComponent<GridLayoutGroup>(), 610, 188, 11, 117, 171, 10, 0);
            inventory.GetComponent<Image>().sprite = null;
            inventory.GetComponent<Image>().color = new Color32(36, 47, 59, 255);

            foreach (var slot in catalog.GetComponentsInChildren<CardGenerator>())
            {
                foreach (var card in slot.GetComponentsInChildren<DeckBuildingCard>())
                    ((RectTransform)card.transform).sizeDelta = catalog.cellSize;

                RectTransform badge = Box(slot.transform, "Count", 139, 3, 42, 30);
                Image background = badge.gameObject.AddComponent<Image>();
                background.color = slate;
                background.raycastTarget = false;
                counters[slot] = Label(badge, "", 0, 0, 42, 30, 18, TextAlignmentOptions.Center);
            }

            Button manage = GameObject.Find("Deck Management Button").GetComponent<Button>();
            Button lobby = GameObject.Find("Enter Button").GetComponent<Button>();
            // 카드 상세 보기 위에 덱 도구와 확인 창을 표시한다.
            manage.GetComponentInParent<Canvas>().sortingOrder = 11;
            GetComponent<Canvas>().sortingOrder = 12;
            RectTransform bar = Stage(manage.transform.parent);
            Label(bar, "덱 구성", 32, 10, 160, 56, 34).color = gold;
            hint = Label(bar, "", 194, 14, 550, 48);
            profile = Control(bar, "기본 프로필", 762, 16, 162, SwitchProfile);
            Control(bar, "기본 덱", 936, 16, 134, () => Replace(DeckRules.StarterDeck, "기본 덱"));
            Control(bar, "덱 관리", 1082, 16, 144, () => SetActiveBoard(true), slate, manage);
            enter = Control(bar, "로비 입장", 1238, 16, 170, connector.JoinLobby, accent, lobby);
            BuildFilters(bar);

            count = Label(bar, "", 32, 550, 430, 48, 25);
            Label(bar, "봇전", 480, 549, 62, 48, 21).color = gold;
            string[] levels = { "쉬움", "보통", "어려움" };
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                bots[i] = Control(bar, levels[i], 548 + i * 115, 552, 105, () => connector.PlayBot(level), accent);
            }
            clear = Control(bar, "비우기", 934, 552, 112, () => Confirm("현재 덱의 카드를 모두 뺄까요?", inventory.Clear));
            copyCode = Control(bar, "코드 복사", 1058, 552, 146, CopyCode);
            Control(bar, "코드 가져오기", 1216, 552, 192, PasteCode);
            BuildBoard();
        }

        private void ConfigureGrid(Transform table, GridLayoutGroup grid, int top, int height, int columns,
            int width, int cardHeight, int horizontal, int vertical)
        {
            grid.transform.SetParent(table, false);
            Place((RectTransform)grid.transform, 16, top, 1408, height);
            grid.padding = new RectOffset();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.cellSize = new Vector2(width, cardHeight);
            grid.spacing = new Vector2(horizontal, vertical);
            grid.childAlignment = TextAnchor.MiddleCenter;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
        }

        private void BuildFilters(Transform bar)
        {
            string[] labels = { "전체", "공격", "행동" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                types.Add(Control(bar, labels[i], 32 + 112 * i, 72, 104, () =>
                    Filter(index == 0 ? null : index == 1, posture)));
            }
            string[] names = { "모든 자세", "폼탁", "플루크", "옥스", "알버" };
            for (int i = 0; i < names.Length; i++)
            {
                PostureType value = i == 0 ? PostureType.None : (PostureType)(1 << (i - 1));
                postures.Add(Control(bar, names[i], 728 + i * 138, 72, 128, () => Filter(attack, value)));
            }
            Filter(null, PostureType.None);
        }

        public void Filter(bool? isAttack, PostureType required)
        {
            attack = isAttack;
            posture = required;
            foreach (var slot in counters.Keys)
                slot.gameObject.SetActive(DeckRules.Matches(slot.CardData, attack, posture));

            foreach (var button in types) button.image.color = slate;
            foreach (var button in postures) button.image.color = slate;
            types[attack == null ? 0 : attack.Value ? 1 : 2].image.color = accent;
            postures[Array.IndexOf(Enum.GetValues(typeof(PostureType)), posture)].image.color = accent;
        }

        private void RefreshInventory()
        {
            List<CardData> cards = inventory.Cards;
            int attacks = cards.Count(data => data.IsAttack);
            count.text = $"내 덱   {cards.Count} / {DeckRules.CardCount}      공격 {attacks}    행동 {cards.Count - attacks}";
            count.color = cards.Count == DeckRules.CardCount ? gold : pale;
            bool valid = DeckRules.IsValid(inventory.Codes);
            save.interactable = copyCode.interactable = valid;
            profile.interactable = !connector.Connection.Online;
            profile.GetComponentInChildren<TMP_Text>().text =
                connector.Connection.Profile.Temporary ? "임시 프로필" : "기본 프로필";
            enter.interactable = valid && !connector.Connection.Online;
            foreach (var bot in bots) bot.interactable = enter.interactable;
            clear.interactable = cards.Count > 0;
            hint.text = cards.Count == DeckRules.CardCount ? "덱 완성! 봇 난이도를 선택하거나 온라인 로비에 입장하세요." :
                "클릭 또는 드래그로 선택   •   우클릭으로 상세 보기   •   종류별 최대 3장";
            hint.color = pale;
            foreach (var pair in counters)
            {
                int copies = cards.Count(card => card.ThisCardCode == pair.Key.CardData.ThisCardCode);
                pair.Value.text = $"{copies}/{DeckRules.CopyLimit}";
                pair.Value.color = copies > 0 ? gold : pale;
                pair.Value.transform.parent.SetAsLastSibling();
            }
        }

        private void BuildBoard()
        {
            Image shade = transform.Find("Background").GetComponent<Image>();
            shade.sprite = null;
            shade.color = new Color(0, 0, 0, 0.78f);
            shade.raycastTarget = true;
            board = shade.gameObject;
            RectTransform window = Stage(shade.transform.parent);
            window.SetParent(shade.transform, false);
            RectTransform body = Box(window, "Deck Library", 210, 100, 1020, 610);
            body.gameObject.AddComponent<Image>().color = ink;
            panel = body.gameObject.AddComponent<CanvasGroup>();
            Label(body, "저장한 덱", 36, 22, 240, 50, 30).color = gold;
            Control(body, "새로고침", 284, 26, 138, GetDeckList);
            Control(body, "프로필 ID 복사", 666, 26, 190, CopyUserId);
            Control(body, "닫기", 872, 26, 112, () => SetActiveBoard(false));

            emptyList = Label(body, "저장한 덱이 없습니다.", 36, 228, 386, 46, 21, TextAlignmentOptions.Center);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i] = Control(body, "", 36, 98 + i * 57, 386, () => SelectDeck(decks[page * rows.Length + row]));
                rows[i].name = $"Deck {i + 1}";
            }
            previous = Control(body, "이전", 36, 450, 100, () => ShowPage(page - 1));
            pageNumber = Label(body, "", 136, 450, 186, 42, 20, TextAlignmentOptions.Center);
            next = Control(body, "다음", 322, 450, 100, () => ShowPage(page + 1));

            selection = Label(body, "", 466, 92, 518, 46, 23);
            userSearchField.transform.SetParent(body, false);
            Place((RectTransform)userSearchField.transform, 466, 153, 518, 58);
            userSearchField.onEndEdit = new TMP_InputField.SubmitEvent();
            userSearchField.fontAsset = font;
            userSearchField.pointSize = 21;
            userSearchField.richText = false;
            userSearchField.characterLimit = 24;
            Image input = userSearchField.GetComponent<Image>();
            input.sprite = null;
            input.type = Image.Type.Simple;
            input.color = slate;
            userSearchField.transition = Selectable.Transition.None;
            userSearchField.textComponent.color = Color.white;
            TMP_Text placeholder = (TMP_Text)userSearchField.placeholder;
            placeholder.font = font;
            placeholder.text = "덱 이름 입력";
            placeholder.color = pale;
            placeholder.fontStyle = FontStyles.Normal;
            save = Control(body, "현재 덱 저장", 466, 226, 518, () => Save(false), accent);
            Label(body, "선택한 덱 관리", 466, 306, 518, 42).color = gold;
            editButtons = new[]
            {
                Control(body, "불러오기", 466, 362, 252, Load),
                Control(body, "이름 변경", 732, 362, 252, Rename),
                Control(body, "새 이름으로 복제", 466, 420, 252, () => Save(true)),
                Control(body, "삭제", 732, 420, 252, Delete, new Color32(120, 53, 47, 255))
            };
            status = Label(body, "", 36, 525, 948, 54);
            SelectDeck(null);
            board.SetActive(false);

            RectTransform overlay = Box(transform, "Confirmation", 0, 0, 0, 0);
            overlay.anchorMax = Vector2.one;
            overlay.anchorMin = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.8f);
            dialog = overlay.gameObject;
            RectTransform question = Box(overlay, "Question", 0, 0, 780, 194);
            question.anchorMin = question.anchorMax = question.pivot = Vector2.one * 0.5f;
            question.gameObject.AddComponent<Image>().color = ink;
            prompt = Label(question, "", 24, 22, 732, 68, 23, TextAlignmentOptions.Center);
            Control(question, "취소", 188, 112, 188, Cancel);
            Control(question, "확인", 404, 112, 188, () =>
            {
                Action action = confirmed;
                Cancel();
                action?.Invoke();
            }, accent);
            Cancel();
        }
    }
}
