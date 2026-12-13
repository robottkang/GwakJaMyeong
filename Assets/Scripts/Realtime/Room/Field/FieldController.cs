using UnityEngine;
using Photon.Pun;

namespace Room
{
    public abstract class FieldController : MonoBehaviourPun
    {
        [Space, SerializeField, ReadOnly]
        protected UserType selfUserType = UserType.None;

        [Header("- References")]
        [SerializeField]
        private StrategyPlan[] strategyPlans = new StrategyPlan[3];
        [SerializeField]
        protected PostureController postureCtrl;

        private FieldState state = new();

        public static bool IsChangingAnyPosture => PlayerController.Instance.PostureCtrl.IsPostureChanging
            || OpponentController.Instance.PostureCtrl.IsPostureChanging;

        public int Hp => state.Hp;
        public string DisplayName => this is PlayerController ? "나" : "상대";
        public UserType SelfUserType => selfUserType;
        public PostureController PostureCtrl => postureCtrl;
        public StrategyPlan[] StrategyPlans => strategyPlans;
        public Card.PlanCard CurrentCard => strategyPlans[DuelManager.StrategyPlanOrder].PlacedPlanCardOnTop;
        public abstract FieldController OpponentField { get; }

        public void SetUserType(UserType userType)
        {
            selfUserType = userType;
            state = DuelManager.Instance.State.GetField(userType);
            postureCtrl.PostureCard.Bind(state);
        }

        public Card.PlanCard GetCard(int index)
        {
            return strategyPlans[index].PlacedPlanCardOnTop;
        }

        public void PlaceCard(GameObject planCard)
        {
            strategyPlans[DuelManager.StrategyPlanOrder].PlaceCard(planCard);
        }

        public virtual void ApplyDamage(int damage)
        {
            if (DuelManager.Instance.HasGameEnded || DuelManager.Instance.HasLethalDamage) return;

            int before = Hp;
            state.ApplyDamage(damage);
            UI.DuelDisplay.Log($"[{DisplayName}] 체력 {before} → {Hp}");

            if (Hp <= 0)
            {
                DuelManager.Instance.OnLethalDamage(this);
            }
        }
    }
}
