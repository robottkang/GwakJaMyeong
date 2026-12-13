using UnityEngine;
using UnityEngine.EventSystems;
using Strategium;

namespace Card
{
    public class DeckBuildingCard : DraggableCard, IPointerDownHandler, IPointerClickHandler
    {
        public bool addedToInventory = false;
        private float timeToStartButtonDown = 0f;
        private Inventory inventory;
        private Vector2 anchorMin, anchorMax, position, size;

        protected override Transform DragParent => inventory.DragLayer;

        protected override void Awake()
        {
            base.Awake();
            CardData = GetComponentInParent<CardGenerator>().CardData;
        }

        public void Initialize(Inventory inventory)
        {
            this.inventory = inventory;
            RectTransform rect = (RectTransform)transform;
            anchorMin = rect.anchorMin;
            anchorMax = rect.anchorMax;
            position = rect.anchoredPosition;
            size = rect.sizeDelta;
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            Vector2 delta = eventData.position - eventData.pressPosition;
            if (!addedToInventory && eventData.button == PointerEventData.InputButton.Left &&
                Mathf.Abs(delta.x) > Mathf.Abs(delta.y) && GetComponentInParent<CardTableScroll>() is CardTableScroll table)
            {
                // 가로 드래그의 이동과 드롭은 카드 대신 스크롤 영역으로 전달한다.
                eventData.eligibleForClick = false;
                eventData.pointerDrag = table.gameObject;
                ExecuteEvents.Execute(table.gameObject, eventData, ExecuteEvents.initializePotentialDrag);
                ExecuteEvents.Execute(table.gameObject, eventData, ExecuteEvents.beginDragHandler);
                return;
            }

            RectTransform rect = (RectTransform)transform;
            Vector2 dragSize = rect.rect.size;
            base.OnBeginDrag(eventData);
            rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
            rect.sizeDelta = dragSize;
            rect.position = PrevPosition;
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
                    inventory.AddCard(this);
                else
                    ReturnToTable();
            }
        }

        public void ReturnToTable()
        {
            addedToInventory = false;
            RectTransform rect = (RectTransform)transform;
            rect.SetParent(OriginParent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            inventory.RemoveCard(gameObject);
        }
    }
}
