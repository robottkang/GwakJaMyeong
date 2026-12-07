using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using System.Linq;

namespace Lobby
{
    public class LobbyManager : MonoBehaviourPunCallbacks
    {
        private Dictionary<string, RoomInfo> allRooms = new();
        private string roomSearchText = string.Empty;

        [SerializeField]
        private GameObject roomItemPrefab;
        [SerializeField]
        private Transform roomViewContent;
        [SerializeField]
        private TMP_InputField createInput;
        private void Start()
        {
            if (PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InLobby)
                PhotonNetwork.JoinLobby();
            UpdateRoomView();
        }

        public override void OnConnectedToMaster()
        {
            if (!PhotonNetwork.InLobby) PhotonNetwork.JoinLobby();
        }

        public void CreateRoom()
        {
            if (createInput.text.Length == 0)
            {
                Debug.Log("input room code to create");
                return;
            }
            PhotonNetwork.CreateRoom(createInput.text, new RoomOptions { MaxPlayers = 2 });
        }

        public void JoinRoom(string roomName)
        {
            PhotonNetwork.JoinRoom(roomName);
        }

        public void LeaveLobby()
        {
            if (PhotonNetwork.InLobby)
                PhotonNetwork.LeaveLobby();
            else
                OnLeftLobby();
        }
        

        public override void OnJoinedRoom()
        {
            PhotonNetwork.LoadLevel("Room");
        }

        public override void OnJoinRoomFailed(short returnCode, string message)
        {
            Debug.Log("Failed to join room: " + message);
        }

        public override void OnRoomListUpdate(List<RoomInfo> roomList)
        {
            foreach (var room in roomList)
            {
                if (room.RemovedFromList)
                    allRooms.Remove(room.Name);
                else
                    allRooms[room.Name] = room;
            }

            UpdateRoomView();
        }

        public void UpdateRoomView()
        {
            Transform content = roomViewContent.GetChild(0);
            foreach (RoomItem item in content.GetComponentsInChildren<RoomItem>())
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }

            foreach (var room in allRooms.Values.OrderBy(room => room.Name))
            {
                if (!room.IsVisible || !room.IsOpen ||
                    (room.MaxPlayers > 0 && room.PlayerCount >= room.MaxPlayers)) continue;
                if (room.Name.IndexOf(roomSearchText, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                RoomItem item = Instantiate(roomItemPrefab, content).GetComponent<RoomItem>();
                item.SetRoomName(room.Name);
            }
        }

        public void SearchRoom(TMP_InputField searchText)
        {
            roomSearchText = searchText.text.Trim();
            UpdateRoomView();
        }

        public override void OnLeftLobby()
        {
            SceneManager.LoadScene(0);
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            Debug.LogError(cause);
            SceneManager.LoadScene(0);
        }
    }
}
