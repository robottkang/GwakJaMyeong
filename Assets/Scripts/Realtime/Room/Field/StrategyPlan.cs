using System.Collections.Generic;
using Card;
using Swordcraft;
using UnityEngine;

namespace Room
{
    public class StrategyPlan : MonoBehaviour
    {
        private ObjectPool pool;
        private Dictionary<string, CardData> cards;
        private FieldController owner;
        private PlanCard original, extra;
        public PlanCard PlacedPlanCardOnTop => extra != null ? extra : original;

        public void Initialize(ObjectPool pool, Dictionary<string, CardData> cards, FieldController owner)
        {
            this.pool = pool;
            this.cards = cards;
            this.owner = owner;
        }

        public static StrategyPlan UnderPointer(Vector2 point)
        {
            if (!Physics.Raycast(Camera.main.ScreenPointToRay(point), out RaycastHit hit,
                Mathf.Infinity, LayerMask.GetMask("Plan Field"))) return null;

            return hit.collider.GetComponentInParent<StrategyPlan>();
        }

        public void ClearStrategyPlan()
        {
            if (original != null) pool.ReturnObject(original.gameObject);
            if (extra != null) pool.ReturnObject(extra.gameObject);
            original = extra = null;
        }

        private PlanCard Create(bool onTop)
        {
            PlanCard card = pool.GetObject(transform).GetComponent<PlanCard>();
            card.Initialize(this, owner, onTop);
            return card;
        }

        public void Place(string code)
        {
            ClearStrategyPlan();
            if (string.IsNullOrEmpty(code)) return;

            original = Create(false);
            original.Show(cards[code], CardDeployment.Placed, null, 0);
        }

        public void Show(DuelField field, int slot)
        {
            if (!field.confirmed)
            {
                ClearStrategyPlan();
                return;
            }

            string source = field.originals[slot];
            string effective = field.plans[slot];
            if (original == null) original = Create(false);
            CardDeployment deployment = (CardDeployment)field.deployments[slot];
            bool hasExtra = !string.IsNullOrEmpty(effective) && effective != source;
            original.Show(string.IsNullOrEmpty(source) ? null : cards[source], deployment, field, slot);

            if (hasExtra)
            {
                if (extra == null) extra = Create(true);
                extra.Show(cards[effective], deployment, field, slot);
            }
            else if (extra != null)
            {
                pool.ReturnObject(extra.gameObject);
                extra = null;
            }
        }
    }
}
