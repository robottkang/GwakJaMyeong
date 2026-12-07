using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Lobby
{
    public class RoomItem : MonoBehaviour
    {
        private string roomName;

        public void SetRoomName(string roomName)
        {
            this.roomName = roomName;
            GetComponent<TextMeshProUGUI>().text = roomName;
        }
    }
}
