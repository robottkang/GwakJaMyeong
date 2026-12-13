using Card;
using Swordcraft;
using System;
using System.Linq;
using UnityEngine;

namespace Room
{
    public class PlayerController : FieldController
    {
        [SerializeField]
        private PlanCardController planCardController;
        [SerializeField]
        private HandManager hand;

        private int[] draft;
        private int turn;
        private string[] cards;
        public bool CanPlan { get; private set; }
        public event Action<DuelCommand> Selected;

        public void Bind(UI.DuelDisplay display)
        {
            planCardController.Bind(display);
            PostureCtrl.Selected += posture => Selected?.Invoke(new DuelCommand { type = "Posture", posture = (int)posture });
            planCardController.Selected += type => Selected?.Invoke(new DuelCommand { type = type });
        }

        public void Render(DuelSnapshot state, bool interactive)
        {
            bool planning = state.request == "Plan";
            if (turn != state.turn || !planning || draft == null || !cards.SequenceEqual(state.hand))
            {
                turn = state.turn;
                cards = state.hand;
                draft = planning ? new[] { -1, -1, -1 } : null;
                if (planning)
                    foreach (var slot in StrategyPlans) slot.ClearStrategyPlan();
            }

            CanPlan = interactive && planning;
            if (!CanPlan)
                foreach (var slot in StrategyPlans) slot.PlacedPlanCardOnTop?.CancelDrag();

            Show(state.self, interactive && state.request == "Posture" ? state.postures : 0, planning);
            hand.Show(cards, draft);
            if (interactive && state.request == "Deploy")
                planCardController.SelectDeployment(StrategyPlans[state.slot], state.canOpen, state.canTurn);
            else
                planCardController.Hide();
        }

        public void PlaceNext(int index)
        {
            if (!CanPlan) return;
            int slot = Array.IndexOf(draft, -1);
            if (slot >= 0) Place(index, StrategyPlans[slot]);
        }

        public bool Place(int index, StrategyPlan destination)
        {
            int slot = Array.IndexOf(StrategyPlans, destination);
            if (!CanPlan || slot < 0 || draft[slot] != -1 || index < 0 || index >= cards.Length || draft.Contains(index))
                return false;

            draft[slot] = index;
            destination.Place(cards[index]);
            hand.Show(cards, draft);
            return true;
        }

        public void Move(StrategyPlan source, StrategyPlan destination)
        {
            if (!CanPlan) return;
            int from = Array.IndexOf(StrategyPlans, source);
            int to = Array.IndexOf(StrategyPlans, destination);
            if (from < 0 || to == from) return;
            if (to < 0)
                draft[from] = -1;
            else
                (draft[from], draft[to]) = (draft[to], draft[from]);

            for (int i = 0; i < draft.Length; i++)
                StrategyPlans[i].Place(draft[i] < 0 ? null : cards[draft[i]]);
            hand.Show(cards, draft);
        }

        public bool Confirm()
        {
            if (!CanPlan || draft.Contains(-1)) return false;
            Selected?.Invoke(new DuelCommand { type = "Plan", cards = draft.ToArray() });
            return true;
        }
    }
}
