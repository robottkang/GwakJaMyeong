using UnityEngine;
using UnityEngine.UI;

namespace Room
{
    public class PlanCardController : MonoBehaviour
    {
        [SerializeField]
        private GameObject opening, turning, disabling;
        [SerializeField]
        private Button openButton, turnButton;
        private Vector3 openScale, turnScale;
        private Camera boardCamera;
        public event System.Action<string> Selected;

        private void Awake()
        {
            boardCamera = Camera.main;
            openScale = openButton.transform.localScale;
            turnScale = turnButton.transform.localScale;
            openButton.onClick.AddListener(() => Choose(true));
            turnButton.onClick.AddListener(() => Choose(false));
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
            PositionButton(openButton, opening, openScale * scale);
            PositionButton(turnButton, turning, turnScale * scale);
        }

        private void PositionButton(Button button, GameObject marker, Vector3 scale)
        {
            // 앵커만 보드의 해당 위치로 옮기고 에디터에서 지정한 버튼의 오프셋은 유지한다.
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = boardCamera.WorldToViewportPoint(marker.transform.position);
            rect.localScale = scale;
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
            openButton.gameObject.SetActive(false);
            turnButton.gameObject.SetActive(false);
        }
    }
}
