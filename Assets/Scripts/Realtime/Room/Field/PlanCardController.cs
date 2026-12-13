using Card;
using UnityEngine;

namespace Room
{
    public class PlanCardController : MonoBehaviour
    {
        [Header("- References")]
        [SerializeField]
        private GameObject opening;
        [SerializeField]
        private GameObject turning;
        [SerializeField]
        private GameObject disabling;
        private bool isSelecting = false;
        private int selectionFrame;
        private StrategyPlan CurrentStrategyPlan => PlayerController.Instance.StrategyPlans[DuelManager.StrategyPlanOrder];
        public bool IsSelecting => isSelecting;
        public bool CanOpen => opening.activeSelf;
        public bool CanTurn => turning.activeSelf;

        private void Awake()
        {
            InactivateOptions();
            PhaseEventBus.Subscribe(Phase.GameOver, InactivateOptions);
        }

        private void Update()
        {
            if (!isSelecting || selectionFrame == Time.frameCount || PhaseManager.CurrentPhase != Phase.Duel || !Input.GetMouseButtonUp(0)) return;
            if (!Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out RaycastHit hitInfo)) return;

            float angle = Vector3.SignedAngle(Vector3.forward, hitInfo.point - transform.position, Vector3.up);
            if (Mathf.Abs(angle) <= 90f && CanOpen)
                Deploy(CardDeployment.Opened);
            else if (CanTurn && (!CanOpen || Mathf.Abs(angle) > 90f))
                Deploy(CardDeployment.Turned);
        }

        public void SelectDeployment(PlanCard planCard)
        {
            isSelecting = true;
            selectionFrame = Time.frameCount;
            transform.position = planCard.CurrentStrategyPlan.transform.position;
            opening.SetActive(planCard.CanOpen(PlayerController.Instance.PostureCtrl.CurrentPosture));
            turning.SetActive(!planCard.Disabled && planCard.CanTurn);
            if (!CanOpen && !CanTurn) Deploy(CardDeployment.Disabled);
        }

        public void Deploy(CardDeployment deployment)
        {
            if (!isSelecting) return;
            PlanCard planCard = CurrentStrategyPlan.FirstPlacedPlanCard;
            if (deployment == CardDeployment.Opened && !CanOpen) return;
            if (deployment == CardDeployment.Turned && !CanTurn) return;
            if (deployment == CardDeployment.Disabled && (CanOpen || CanTurn)) return;
            if (deployment == CardDeployment.Placed) return;

            InactivateOptions();
            switch (deployment)
            {
                case CardDeployment.Opened:
                    planCard.Open();
                    break;
                case CardDeployment.Turned:
                    planCard.Turn();
                    break;
                case CardDeployment.Disabled:
                    planCard.Disable();
                    break;
            }

            // 듀플리에렌이 실제로 복사한 경우에만 이전 카드의 정보를 공개한다.
            PlayerController.Instance.SendDeployment();
        }

        private void InactivateOptions()
        {
            isSelecting = false;
            opening.SetActive(false);
            disabling.SetActive(false);
            turning.SetActive(false);
        }
    }
}
