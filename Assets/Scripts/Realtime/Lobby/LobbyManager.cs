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
        private List<RoomInfo> allRooms = new();
        private List<RoomInfo> viewRooms = new();
        private bool isSearching = false;

        [SerializeField]
        private float rerollCoolTime = 60f;
        private float nextRerollTime = 0f;
        [SerializeField]
        private GameObject roomItemPrefab;
        [SerializeField]
        private Transform roomViewContent;
        [SerializeField]
        private TMP_InputField createInput;
        [SerializeField]
        private TMP_InputField joinSearchInput;

        private void Update()
        {
            if (Time.time > nextRerollTime && !isSearching)
            {
                UpdateRoomView();
            }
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
            allRooms = new List<RoomInfo>(roomList);
        }

        public void UpdateRoomView()
        {
            foreach (var room in viewRooms)
            {
                if (!(room.IsVisible && room.IsOpen)) continue;

                Instantiate(roomItemPrefab, roomViewContent.GetChild(0)).GetComponent<RoomItem>();
            }

            nextRerollTime = Time.time + rerollCoolTime;
        }

        public void SearchRoom(TMP_InputField searchText)
        {

        }

        public override void OnLeftLobby()
        {
            SceneManager.LoadScene(0);
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            Debug.LogError(cause);
            PhotonNetwork.JoinLobby();
        }
    }
}
