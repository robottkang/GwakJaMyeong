using UnityEngine;
using UnityEngine.EventSystems;
using Room;

namespace Card
{
    public class RoomCard : DraggableCard
    {
        private bool CanDrag => PhaseManager.CurrentPhase == Phase.StrategyPlan && !PlayerController.Instance.IsReadyPlanCard;

        public override void OnBeginDrag(PointerEventData eventData)
        {
            if (!CanDrag) return;

            base.OnBeginDrag(eventData);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (!CanDrag) return;

            base.OnEndDrag(eventData);

            Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out RaycastHit hitInfo, Mathf.Infinity, LayerMask.GetMask("Plan Field"));

            StrategyPlan strategyPlan;
            if (hitInfo.collider != null && (strategyPlan = hitInfo.collider.GetComponentInParent<StrategyPlan>()).PlacedPlanCardOnTop == null)
            {
                PlanCard planCard = ObjectPool.GetObject("Card Pool").GetComponent<PlanCard>();
                planCard.Initialize(CardData, PlayerController.Instance);
                planCard.CanMove = true;
                strategyPlan.PlaceCard(planCard.gameObject);
                ObjectPool.ReturnObject("Hand Pool", gameObject);
            }
            else
            {
                ObjectPool.ReturnObject("Hand Pool", gameObject);
                HandManager.Instance.AddCard(CardData);
            }
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (!CanDrag) return;

            base.OnDrag(eventData);
        }
    }
}
