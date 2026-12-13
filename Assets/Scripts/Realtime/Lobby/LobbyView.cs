using Swordcraft;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lobby
{
    public partial class LobbyManager
    {
        private static readonly Color ink = new Color32(22, 30, 39, 255);
        private static readonly Color paper = new Color32(36, 47, 59, 255);
        internal static readonly Color Slate = new Color32(49, 66, 82, 255);
        internal static readonly Color Accent = new Color32(29, 109, 102, 255);
        internal static readonly Color Gold = new Color32(238, 200, 135, 255);
        private TMP_FontAsset font;
        private TMP_Text roomsTitle, empty, status;

        private void ShowStatus(string message)
        {
            pending = false;
            status.text = string.IsNullOrEmpty(message) ? "대기 중인 방을 클릭하면 참가합니다." : message;
        }

        private void BuildView()
        {
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
            CanvasScaler scaler = createInput.GetComponentInParent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Transform canvas = scaler.transform;
            Paint(canvas.Find("Background"), ink);
            canvas.Find("Leave Button").gameObject.SetActive(false);

            Transform body = new GameObject("Lobby Layout", typeof(RectTransform)).transform;
            body.SetParent(canvas, false);
            var rect = (RectTransform)body;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.sizeDelta = scaler.referenceResolution;
            rect.anchoredPosition = Vector2.zero;
            Label(body, "온라인 로비", 58, 34, 600, 54, 36).color = Gold;
            status = Label(body, "", 58, 636, 1164, 50, 21);
            Transform back = canvas.Find("Strategium Button");
            back.gameObject.SetActive(true);
            back.SetParent(body, false);
            StyleButton(back, "덱 편성으로", 1042, 34, 180, Slate);

            Transform create = createInput.transform.parent;
            create.SetParent(body, false);
            Position(create, 58, 118, 398, 500);
            Paint(create, paper);
            Label(create, "방 만들기", 32, 24, 320, 44, 26).color = Gold;
            Label(create, "친구와 함께할 방 이름을 정하세요.", 32, 90, 338, 38, 19);
            StyleInput(createInput, "방 이름 입력", 32, 146, 334);
            StyleButton(create.Find("Create Button"), "새 방 만들기", 32, 214, 334, Accent);
            Label(create, "대전 방식     1 대 1", 32, 338, 330, 34, 20).color = Gold;
            Label(create, "두 플레이어가 준비를 마치면\n선택한 덱으로 대전이 시작됩니다.", 32, 378, 334, 78, 19);

            Transform list = roomViewContent.parent.parent;
            list.SetParent(body, false);
            Position(list, 488, 118, 734, 500);
            Paint(list, paper);
            roomsTitle = Label(list, "", 28, 24, 440, 44, 26);
            roomsTitle.color = Gold;
            var search = list.Find("Search InputField").GetComponent<TMP_InputField>();
            StyleInput(search, "방 이름 검색", 28, 86, 544);
            search.onValueChanged.AddListener(_ => SearchRoom(search));
            StyleButton(list.Find("Search Button"), "검색", 584, 86, 122, Accent);
            Button refresh = StyleButton(list.Find("Reroll Button"), "새로고침", 584, 22, 122, Slate);
            refresh.onClick.AddListener(() => connection.Send(new ClientMessage { type = "List" }));

            Transform scroll = roomViewContent.parent;
            Position(scroll, 28, 156, 678, 316);
            Paint(scroll, paper);
            scroll.GetComponent<ScrollRect>().scrollSensitivity = 36;
            Transform scrollbar = scroll.Find("Scrollbar Vertical");
            if (scrollbar != null) scrollbar.gameObject.SetActive(false);
            var viewport = (RectTransform)roomViewContent;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.GetChild(0).GetComponent<VerticalLayoutGroup>().spacing = 8;
            empty = Label(list, "", 42, 254, 650, 80, 20);
            empty.alignment = TextAlignmentOptions.Center;
        }

        private void StyleInput(TMP_InputField input, string text, int x, int y, int width)
        {
            Position(input.transform, x, y, width, 50);
            input.fontAsset = font;
            input.pointSize = 20;
            input.characterLimit = 24;
            input.richText = false;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.transition = Selectable.Transition.None;
            input.textComponent.color = Color.white;
            Paint(input.transform, ink);
            var placeholder = (TMP_Text)input.placeholder;
            placeholder.font = font;
            placeholder.text = text;
            placeholder.fontStyle = FontStyles.Normal;
            placeholder.color = new Color32(172, 184, 196, 255);
        }

        private Button StyleButton(Transform target, string text, int x, int y, int width, Color color)
        {
            Position(target, x, y, width, 50);
            Paint(target, color);
            TMP_Text label = target.GetComponentInChildren<TMP_Text>();
            label.font = font;
            label.color = Color.white;
            label.enableAutoSizing = false;
            label.fontSize = 20;
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            return target.GetComponent<Button>();
        }

        private TMP_Text Label(Transform parent, string text, int x, int y, int width, int height, int size)
        {
            var rect = new GameObject("Label", typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            Position(rect, x, y, width, height);
            TMP_Text label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.color = new Color32(211, 222, 228, 255);
            label.richText = false;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Left;
            label.text = text;
            label.raycastTarget = false;
            return label;
        }

        private static void Paint(Transform target, Color color)
        {
            if (!target.TryGetComponent(out Image image))
                image = target.gameObject.AddComponent<Image>();
            image.sprite = null;
            image.color = color;
        }

        private static void Position(Transform target, int x, int y, int width, int height)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
