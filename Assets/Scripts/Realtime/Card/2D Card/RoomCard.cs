using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Room;

namespace Card
{
    public class RoomCard : DraggableCard
    {
        [ReadOnly, SerializeField]
        private bool canMove = false;

        protected override void Awake()
        {
            base.Awake();

            PhaseEventBus.Subscribe(Phase.StrategyPlan, () =>
            {
                canMove = true;
            });
            PhaseEventBus.Subscribe(Phase.Duel, () => 
            {
                canMove = false;
            });
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            if (!canMove || PlayerController.Instance.IsReadyPlanCard) return;

            base.OnBeginDrag(eventData);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (!canMove || PlayerController.Instance.IsReadyPlanCard) return;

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
            if (!canMove || PlayerController.Instance.IsReadyPlanCard) return;

            base.OnDrag(eventData);
        }
    }
}
