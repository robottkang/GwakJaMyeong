using System.Collections;
using System.Collections.Generic;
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

        protected int hp = 10;

        public static bool IsChangingAnyPosture => PlayerController.Instance.PostureCtrl.IsPostureChanging
            || OpponentController.Instance.PostureCtrl.IsPostureChanging;

        public int Hp => hp;
        public UserType SelfUserType => selfUserType;
        public PostureController PostureCtrl => postureCtrl;
        public StrategyPlan[] StrategyPlans => strategyPlans;
        public Card.PlanCard CurrentCard => strategyPlans[DuelManager.StrategyPlanOrder].PlacedPlanCardOnTop;
        public abstract FieldController OpponentField { get; }

        public void SetUserType(UserType userType)
        {
            selfUserType = userType;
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

            hp -= damage;

            if (hp <= 0)
            {
                DuelManager.Instance.OnLethalDamage(this);
            }
        }
    }
}
