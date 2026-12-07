using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lobby
{
    public class RoomItem : MonoBehaviour, IPointerClickHandler
    {
        private string roomName;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                FindObjectOfType<LobbyManager>().JoinRoom(roomName);
        }

        public void SetRoomName(string roomName)
        {
            this.roomName = roomName;
            GetComponentInChildren<TextMeshProUGUI>().text = roomName;
        }
    }
}
