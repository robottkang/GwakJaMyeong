using System;
using Swordcraft;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lobby
{
    public class RoomItem : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField]
        private TMP_Text roomNameText;
        [SerializeField]
        private TMP_Text playersText;
        [SerializeField]
        private Image background;
        [SerializeField]
        private Color hoverColor;

        private string roomName;
        private Action<string> join;
        private Color normalColor;

        public void Initialize(RoomInfo room, Action<string> join)
        {
            roomName = room.name;
            this.join = join;
            normalColor = background.color;
            roomNameText.text = roomName;
            playersText.text = $"{room.players} / 2";
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                join?.Invoke(roomName);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            background.color = hoverColor;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            background.color = normalColor;
        }
    }
}
