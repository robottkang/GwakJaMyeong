using Swordcraft;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lobby
{
    public partial class LobbyManager
    {
        [SerializeField]
        private TMP_InputField searchInput;
        [SerializeField]
        private Button refreshButton;
        [SerializeField]
        private TMP_Text roomCount;
        [SerializeField]
        private TMP_Text empty;
        [SerializeField]
        private TMP_Text status;

        private string defaultStatus;
        private string emptyMessage;

        private void BindView()
        {
            defaultStatus = status.text;
            emptyMessage = empty.text;
            searchInput.onValueChanged.AddListener(_ => SearchRoom(searchInput));
            refreshButton.onClick.AddListener(() => connection.Send(new ClientMessage { type = "List" }));
        }

        private void ShowStatus(string message)
        {
            pending = false;
            status.text = string.IsNullOrEmpty(message) ? defaultStatus : message;
        }

        private void ShowRooms(int count)
        {
            roomCount.text = count.ToString();
            empty.text = roomSearchText.Length == 0 ? emptyMessage : "검색한 이름과 일치하는 방이 없습니다.";
            empty.gameObject.SetActive(count == 0);
        }
    }
}
