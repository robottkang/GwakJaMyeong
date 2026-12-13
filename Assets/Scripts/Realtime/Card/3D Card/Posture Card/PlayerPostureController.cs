using Card.Posture;
using UnityEngine;

namespace Room
{
    public class PlayerPostureController : PostureController
    {
        [Header("- Posture Objects")]
        [SerializeField]
        private PostureInfo[] postureInfos = new PostureInfo[4];

        private int selectionFrame;

        private void Start()
        {
            UpdatePostureInfos();
        }

        private void LateUpdate()
        {
            if (!IsPostureChanging || selectionFrame == Time.frameCount || !Input.GetMouseButtonUp(0)) return;
            if (UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() == true) return;
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane board = new(Vector3.up, transform.position);
            if (!board.Raycast(ray, out float distance)) return;

            Vector3 point = ray.GetPoint(distance);
            ChangePosture(point, Vector3.SignedAngle(Vector3.forward, point - transform.position, Vector3.up));
        }

        private void ChangePosture(Vector3 point, float angle)
        {
            foreach (var postureInfo in postureInfos)
            {
                if (!CanChoose(postureInfo.posture) ||
                    Vector3.Distance(point, postureInfo.postureObject.transform.position) > 0.95f) continue;
                if ((postureInfo.startAngle < postureInfo.endAngle && postureInfo.startAngle <= angle && angle <= postureInfo.endAngle) ||
                    (postureInfo.startAngle > postureInfo.endAngle && (postureInfo.startAngle <= angle || angle <= postureInfo.endAngle)))
                {
                    Choose(postureInfo.posture);
                    return;
                }
            }
        }

        protected override void UpdatePostureInfos()
        {
            selectionFrame = Time.frameCount;
            foreach (var postureInfo in postureInfos)
                postureInfo.postureObject.SetActive(CanChoose(postureInfo.posture));
        }

        [System.Serializable]
        private struct PostureInfo
        {
            public PostureType posture;
            public GameObject postureObject;
            [Tooltip("The forward direction is zero degrees")]
            [Range(-180f, 180f)]
            public float startAngle;
            [Range(-180f, 180f)]
            public float endAngle;
        }
    }
}
