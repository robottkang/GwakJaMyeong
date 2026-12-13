using Room;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Card
{
    public class RoomCard : DraggableCard, IPointerClickHandler
    {
        private PlayerController player;
        private int index;
        private Transform hand;

        public void Initialize(PlayerController player, int index, CardData data)
        {
            this.player = player;
            this.index = index;
            hand = transform.parent;
            image.raycastTarget = true;
            CardData = data;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging)
                player.PlaceNext(index);
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            if (!player.CanPlan || eventData.button != PointerEventData.InputButton.Left) return;
            eventData.eligibleForClick = false;
            base.OnBeginDrag(eventData);
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (player.CanPlan && !image.raycastTarget && eventData.button == PointerEventData.InputButton.Left) base.OnDrag(eventData);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && hand != null && !image.raycastTarget) CancelDrag();
        }

        public void CancelDrag()
        {
            image.raycastTarget = true;
            if (transform.parent != hand) transform.SetParent(hand, false);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || image.raycastTarget || eventData.button != PointerEventData.InputButton.Left) return;
            base.OnEndDrag(eventData);
            if (player.Place(index, StrategyPlan.UnderPointer(eventData.position))) return;
            transform.SetParent(hand, false);
        }
    }
}
