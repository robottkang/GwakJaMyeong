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
            if (UI.DuelDisplay.IsPointerOverControls) return;
            if (UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() == true) return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane board = new(Vector3.up, transform.position);
            if (!board.Raycast(ray, out float distance)) return;

            Vector3 point = ray.GetPoint(distance);
            const float selectionRadius = 1f;
            if (Vector3.Distance(point, opening.transform.position) <= selectionRadius)
                Deploy(CardDeployment.Opened);
            else if (Vector3.Distance(point, turning.transform.position) <= selectionRadius)
                Deploy(CardDeployment.Turned);
        }

        public void SelectDeployment(PlanCard planCard)
        {
            isSelecting = true;
            selectionFrame = Time.frameCount;
            transform.position = planCard.CurrentStrategyPlan.transform.position;
            opening.SetActive(planCard.CanOpen(PlayerController.Instance.PostureCtrl.CurrentPosture));
            turning.SetActive(!planCard.Disabled && planCard.CanTurn);
            if (CanOpen) return;

            if (CanTurn)
            {
                UI.DuelDisplay.Feedback("현재 자세에서는 공개할 수 없어 카드를 꺾습니다.");
                Deploy(CardDeployment.Turned);
            }
            else
            {
                UI.DuelDisplay.Feedback(planCard.Disabled ? "비활성화된 카드입니다." : "공개와 꺾기를 모두 할 수 없습니다.");
                Deploy(CardDeployment.Disabled);
            }
        }

        public void Deploy(CardDeployment deployment)
        {
            if (!isSelecting || deployment == CardDeployment.Placed) return;
            PlanCard planCard = CurrentStrategyPlan.FirstPlacedPlanCard;
            deployment = DuelResolver.ChooseDeployment(CanOpen, CanTurn, deployment);
            if (deployment == CardDeployment.Placed)
            {
                UI.DuelDisplay.Feedback("상대 카드의 효과로 꺾을 수 없습니다. 공개를 선택하세요.");
                return;
            }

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
