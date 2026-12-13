using Card;
using UnityEngine;

namespace Room
{
    public class PlayerController : FieldController
    {
        [SerializeField]
        PlanCardController planCardController;

        public PlanCardController PlanCardController => planCardController;
        public bool IsReadyPlanCard { get; set; } = false;
        public override FieldController OpponentField => OpponentController.Instance;

        public static PlayerController Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private PlanCommitment commitment;

        public bool SendPlanCards()
        {
            if (IsReadyPlanCard || PhaseManager.CurrentPhase != Phase.StrategyPlan) return false;

            var codes = new CardData.CardCode[StrategyPlans.Length];
            for (int i = 0; i < codes.Length; i++)
            {
                PlanCard card = GetCard(i);
                if (card == null || card.CardData == null) return false;
                codes[i] = card.CardData.ThisCardCode;
            }

            commitment = new PlanCommitment(PhaseManager.TurnCount, codes);
            if (!DuelManager.Instance.Send(DuelEventCode.ConfirmPlan, commitment.Hashes)) return false;

            IsReadyPlanCard = true;
            return true;
        }

        public void SendDeployment()
        {
            int slot = DuelManager.StrategyPlanOrder;
            PlanCard original = StrategyPlans[slot].FirstPlacedPlanCard;
            CardPlay play = commitment.CreatePlay(slot, original.CurrentDeployment, original != CurrentCard);
            DuelManager.Instance.Send(DuelEventCode.SetCardDeployment, play);
        }
    }
}
