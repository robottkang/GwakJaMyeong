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
        private string roomName;
        private Action<string> join;
        private Image background;

        public void Initialize(RoomInfo room, TMP_FontAsset font, Action<string> join)
        {
            roomName = room.name;
            this.join = join;
            ((RectTransform)transform).sizeDelta = new Vector2(676, 58);
            background = GetComponent<Image>();
            background.sprite = null;
            background.color = LobbyManager.Slate;

            TMP_Text label = GetComponentInChildren<TMP_Text>();
            label.font = font;
            label.color = Color.white;
            label.enableAutoSizing = false;
            label.fontSize = 20;
            label.alignment = TextAlignmentOptions.Left;
            label.richText = false;
            label.text = roomName;

            TMP_Text action = Instantiate(label, transform);
            action.alignment = TextAlignmentOptions.Right;
            action.color = LobbyManager.Gold;
            action.text = $"{room.players} / 2     참가  >";
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                join?.Invoke(roomName);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (background != null) background.color = LobbyManager.Accent;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (background != null) background.color = LobbyManager.Slate;
        }
    }
}
