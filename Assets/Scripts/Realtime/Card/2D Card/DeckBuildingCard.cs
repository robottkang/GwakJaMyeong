using UnityEngine;
using UnityEngine.EventSystems;
using Strategium;

namespace Card
{
    public class DeckBuildingCard : DraggableCard, IPointerDownHandler, IPointerClickHandler
    {
        public bool addedToInventory = false;
        private float timeToStartButtonDown = 0f;

        public override void OnBeginDrag(PointerEventData eventData)
        {
            base.OnBeginDrag(eventData);
            addedToInventory = false;
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            base.OnEndDrag(eventData);

            if (!addedToInventory) ReturnToTable();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            timeToStartButtonDown = Time.time;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!eventData.dragging && Time.time - timeToStartButtonDown < 0.5f && eventData.button == PointerEventData.InputButton.Left)
            {
                if (!addedToInventory)
                    Inventory.Instance.AddCard(this);
                else
                    ReturnToTable();
            }
        }

        public void ReturnToTable()
        {
            addedToInventory = false;
            RectTransform rect = (RectTransform)transform;
            rect.SetParent(OriginParent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = ((RectTransform)OriginParent).rect.size;
            Inventory.Instance.RemoveCard(gameObject);
        }
    }
}
