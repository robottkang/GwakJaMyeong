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

            if (!addedToInventory) ComeBackToSpace();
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
                    FindObjectOfType<Inventory>().AddCard(this);
                else
                    ComeBackToSpace();
            }
        }

        private void ComeBackToSpace()
        {
            addedToInventory = false;
            Inventory.RemoveCard(gameObject);
            transform.position = OriginParent.position;
            transform.SetParent(OriginParent);
            transform.GetComponent<RectTransform>().sizeDelta = transform.parent.GetComponent<RectTransform>().sizeDelta;
        }
    }
}
