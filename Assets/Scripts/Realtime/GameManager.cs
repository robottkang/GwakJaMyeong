#if UNITY_EDITOR
using UnityEditor;
#endif
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UI;

public class GameManager : SingletonMonoBehaviour<GameManager>
{
    [SerializeField]
    private ExitConfirmation confirmationPrefab;

    private ExitConfirmation confirmation;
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
        confirmation.gameObject.SetActive(false);
        Destroy(confirmation.gameObject);
        confirmation = null;
    }

    private void Confirm(string question, string accept, UnityAction action)
    {
        if (IsConfirming) return;

        EventSystem.current?.SetSelectedGameObject(null);
        // 현재 씬에만 두어 재접속 실패 등으로 장면이 바뀌어도 이전 콜백이 남지 않는다.
        confirmation = Instantiate(confirmationPrefab);
        confirmation.name = confirmationPrefab.name;
        confirmation.Show(question, accept, CancelConfirmation, () =>
        {
            CancelConfirmation();
            action();
        });
    }
}
