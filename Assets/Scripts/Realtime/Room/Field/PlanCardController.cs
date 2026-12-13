using UnityEngine;
using UnityEngine.EventSystems;

namespace Room
{
    public class PlanCardController : MonoBehaviour
    {
        [SerializeField]
        private GameObject opening, turning, disabling;
        private int selectionFrame;
        public event System.Action<string> Selected;

        private void Awake() => Hide();

        public void SelectDeployment(StrategyPlan plan, bool canOpen, bool canTurn)
        {
            selectionFrame = Time.frameCount;
            transform.position = plan.transform.position;
            opening.SetActive(canOpen);
            turning.SetActive(canTurn);
        }

        private void Update()
        {
            if ((!opening.activeSelf && !turning.activeSelf) || selectionFrame == Time.frameCount ||
                !Input.GetMouseButtonUp(0) || EventSystem.current?.IsPointerOverGameObject() == true) return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane board = new(Vector3.up, transform.position);
            if (!board.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            if (opening.activeSelf && Vector3.Distance(point, opening.transform.position) <= 1f)
                Choose(true);
            else if (turning.activeSelf && Vector3.Distance(point, turning.transform.position) <= 1f)
                Choose(false);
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
        }
    }
}
