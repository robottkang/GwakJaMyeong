using Card;
using Swordcraft;
using System.Collections.Generic;
using UnityEngine;

namespace Room
{
    public abstract class FieldController : MonoBehaviour
    {
        [SerializeField]
        private StrategyPlan[] strategyPlans;
        [SerializeField]
        private PostureController postureCtrl;
        [SerializeField]
        private CardStackController deck, dust;

        public int Hp { get; private set; } = 10;
        public PostureController PostureCtrl => postureCtrl;
        public StrategyPlan[] StrategyPlans => strategyPlans;
        public PlanCard GetCard(int index) => strategyPlans[index].PlacedPlanCardOnTop;

        public void Initialize(ObjectPool pool, Dictionary<string, CardData> cards)
        {
            foreach (var plan in strategyPlans)
                plan.Initialize(pool, cards, this);
        }

        public void Show(DuelField field, int postures, bool keepDraft)
        {
            Hp = field.hp;
            postureCtrl.Show(field.posture, postures);
            deck.SetCount(field.deckCount);
            dust.SetCount(field.discardCount);
            if (keepDraft) return;

            for (int i = 0; i < strategyPlans.Length; ++i)
                strategyPlans[i].Show(field, i);
        }
    }
}
