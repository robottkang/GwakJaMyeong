using Room;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Card
{
    public class RoomCard : DraggableCard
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

        public override void OnBeginDrag(PointerEventData eventData)
        {
            if (player.CanPlan) base.OnBeginDrag(eventData);
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (player.CanPlan) base.OnDrag(eventData);
        }

        public void CancelDrag()
        {
            image.raycastTarget = true;
            if (transform.parent != hand) transform.SetParent(hand, false);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || image.raycastTarget) return;
            base.OnEndDrag(eventData);
            if (player.Place(index, StrategyPlan.UnderPointer(eventData.position))) return;
            transform.SetParent(hand, false);
        }
    }
}
