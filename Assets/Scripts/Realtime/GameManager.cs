#if UNITY_EDITOR
using UnityEditor;
#endif
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GameManager : SingletonMonoBehaviour<GameManager>
{
    private GameObject confirmation;
    public bool IsConfirming => confirmation != null;

    private void LateUpdate()
    {
        // 입력란의 기본 Esc 처리(편집 취소)가 끝난 다음에 화면 이동 여부를 결정한다.
        if (IsPrimary && Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
    }

    public void HandleEscape()
    {
        if (IsConfirming)
        {
            CancelConfirmation();
            return;
        }

        EventSystem events = EventSystem.current;
        GameObject selected = events?.currentSelectedGameObject;
        if (selected != null && selected.GetComponentInParent<TMP_InputField>() != null)
        {
            events.SetSelectedGameObject(null);
            return;
        }

        if (FindObjectOfType<Strategium.DeckManager>()?.TryCloseOverlay() == true) return;
        if (FindObjectOfType<UI.DisplayManager>()?.CloseDisplay() == true) return;

        var room = FindObjectOfType<Room.RoomManager>();
        if (room != null)
        {
            room.RequestLeave();
            return;
        }

        var lobby = FindObjectOfType<Lobby.LobbyManager>();
        if (lobby != null)
        {
            lobby.LeaveLobby();
            return;
        }

        Confirm("게임을 종료할까요?", "종료", Quit);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void ConfirmLeave(UnityAction leave)
    {
        Confirm("대전을 중단하고 나갈까요?", "나가기", leave);
    }

    public void CancelConfirmation()
    {
        if (!IsConfirming) return;
        Destroy(confirmation);
        confirmation = null;
    }

    private void Confirm(string question, string accept, UnityAction action)
    {
        if (IsConfirming) return;

        EventSystem.current?.SetSelectedGameObject(null);
        // 현재 씬에만 두어 재접속 실패 등으로 장면이 바뀌어도 이전 콜백이 남지 않는다.
        confirmation = new GameObject("Exit Confirmation", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = confirmation.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = confirmation.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        confirmation.AddComponent<GraphicRaycaster>();

        RectTransform shade = Box(confirmation.transform, "Shade", Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
        RectTransform body = Box(shade, "Dialog", Vector2.zero, new Vector2(540, 190));
        body.gameObject.AddComponent<Image>().color = new Color32(22, 30, 39, 255);
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
        Label(body, question, font, 34, 25);
        Choice(body, "취소", font, -115, new Color32(49, 66, 82, 255), CancelConfirmation);
        Choice(body, accept, font, 115, new Color32(134, 59, 51, 255), () =>
        {
            CancelConfirmation();
            action();
        });
    }

    private RectTransform Box(Transform parent, string title, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private void Label(RectTransform parent, string text, TMP_FontAsset font, int y, int size)
    {
        RectTransform rect = Box(parent, "Label", new Vector2(0, y), new Vector2(parent.sizeDelta.x, 48));
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
    }

    private void Choice(Transform parent, string text, TMP_FontAsset font, int x, Color color, UnityAction click)
    {
        RectTransform rect = Box(parent, text, new Vector2(x, -40), new Vector2(210, 50));
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(click);
        Label(rect, text, font, 0, 21);
    }
}
