using System;
using System.Linq;
using Strategium;
using Swordcraft;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lobby
{
    public partial class LobbyManager : MonoBehaviour
    {
        [SerializeField]
        private GameObject roomItemPrefab;
        [SerializeField]
        private Transform roomViewContent;
        [SerializeField]
        private TMP_InputField createInput;

        private GameConnection connection;
        private string roomSearchText = string.Empty;
        private bool pending;

        private void Start()
        {
            connection = FindObjectOfType<GameConnection>();
            if (connection == null || !connection.Online)
            {
                SceneManager.LoadScene("Strategium");
                return;
            }

            BindView();
            connection.Received += OnMessage;
            connection.StatusChanged += ShowStatus;
            ShowStatus(connection.ConnectionStatus);
            UpdateRoomView();
        }

        private void OnDestroy()
        {
            if (connection == null) return;
            connection.Received -= OnMessage;
            connection.StatusChanged -= ShowStatus;
        }

        private void OnMessage(ServerMessage message)
        {
            if (message.type == "Rooms") UpdateRoomView();
            if (message.type == "Error") ShowStatus(message.message);
        }

        public void CreateRoom()
        {
            if (!DeckRules.TryName(createInput.text, out string room))
            {
                ShowStatus("방 이름을 한글, 영문, 숫자, 공백, _와 -로 입력하세요. (1~24자)");
                return;
            }

            Enter("Create", room);
        }

        public void JoinRoom(string roomName) => Enter("Join", roomName);

        private void Enter(string type, string name)
        {
            if (pending || !connection.Connected) return;

            pending = true;
            status.text = "대기실에 입장하고 있습니다.";
            connection.Send(new ClientMessage { type = type, room = name });
        }

        public void LeaveLobby()
        {
            connection.BackToDeck();
        }

        public void SearchRoom(TMP_InputField searchText)
        {
            roomSearchText = searchText.text.Trim();
            UpdateRoomView();
        }

        public void UpdateRoomView()
        {
            foreach (RoomItem item in roomViewContent.GetComponentsInChildren<RoomItem>())
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }

            int count = 0;
            foreach (var room in connection.Rooms.OrderBy(room => room.name))
            {
                if (room.playing || room.players >= 2) continue;
                if (room.name.IndexOf(roomSearchText, StringComparison.OrdinalIgnoreCase) < 0) continue;

                RoomItem item = Instantiate(roomItemPrefab, roomViewContent).GetComponent<RoomItem>();
                item.Initialize(room, JoinRoom);
                count++;
            }

            ShowRooms(count);
        }
    }
}
