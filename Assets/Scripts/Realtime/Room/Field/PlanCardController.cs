using UnityEngine;

namespace Room
{
    public class PlanCardController : MonoBehaviour
    {
        [SerializeField]
        private GameObject opening, turning, disabling;
        private RectTransform openButton, turnButton;
        private Camera boardCamera;
        public event System.Action<string> Selected;

        private void Awake() => Hide();

        public void Bind(UI.DuelDisplay display)
        {
            boardCamera = Camera.main;
            opening.GetComponent<SpriteRenderer>().enabled = false;
            turning.GetComponent<SpriteRenderer>().enabled = false;
            openButton = display.DeploymentButton("공개", () => Choose(true), new Color32(22, 93, 91, 255));
            turnButton = display.DeploymentButton("꺾기", () => Choose(false), new Color32(119, 69, 37, 255));
            Hide();
        }

        public void SelectDeployment(StrategyPlan plan, bool canOpen, bool canTurn)
        {
            transform.position = plan.transform.position;
            opening.SetActive(canOpen);
            turning.SetActive(canTurn);
            openButton.gameObject.SetActive(canOpen);
            turnButton.gameObject.SetActive(canTurn);
            PositionButtons();
        }

        private void LateUpdate()
        {
            if (opening.activeSelf || turning.activeSelf) PositionButtons();
        }

        private void PositionButtons()
        {
            // 넓은 화면에서는 손패와 겹치지 않도록 보드의 높이에 맞춘다.
            float scale = Mathf.Min(1f, 1600f * Screen.height / (900f * Mathf.Max(1, Screen.width)));
            openButton.localScale = turnButton.localScale = Vector3.one * scale;
            openButton.position = (Vector2)boardCamera.WorldToScreenPoint(opening.transform.position);
            turnButton.position = (Vector2)boardCamera.WorldToScreenPoint(turning.transform.position);
        }

        public void Choose(bool open)
        {
            if (open ? opening.activeSelf : turning.activeSelf)
                Selected?.Invoke(open ? "Open" : "Turn");
        }

        public void Hide()
        {
            opening.SetActive(false);
            disabling.SetActive(false);
            turning.SetActive(false);
            if (openButton != null) openButton.gameObject.SetActive(false);
            if (turnButton != null) turnButton.gameObject.SetActive(false);
        }
    }
}
