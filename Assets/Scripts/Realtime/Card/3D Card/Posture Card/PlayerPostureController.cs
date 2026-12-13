using Card.Posture;
using UnityEngine;

namespace Room
{
    public class PlayerPostureController : PostureController
    {
        [Header("- Posture Objects")]
        [SerializeField]
        private PostureInfo[] postureInfos = new PostureInfo[4];

        protected override FieldController Owner => PlayerController.Instance;
        private int selectionFrame;

        private void Start()
        {
            UpdatePostureInfos();
        }

        private void Update()
        {
            if (!isPostureChanging || selectionFrame == Time.frameCount || !Input.GetMouseButtonUp(0)) return;
            if (UI.DuelDisplay.IsPointerOverControls) return;
            if (UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() == true) return;
            if (!Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out RaycastHit hitInfo,
                Mathf.Infinity, LayerMask.GetMask("Board"))) return;

            Vector3 direction = hitInfo.point - transform.position;
            if (direction.magnitude > 1f)
                ChangePosture(Vector3.SignedAngle(Vector3.forward, direction, Vector3.up));
        }

        private void ChangePosture(float angle)
        {
            foreach (var postureInfo in postureInfos)
            {
                if (!CanChoose(postureInfo.posture)) continue;
                if ((postureInfo.startAngle < postureInfo.endAngle && postureInfo.startAngle <= angle && angle <= postureInfo.endAngle) ||
                    (postureInfo.startAngle > postureInfo.endAngle && (postureInfo.startAngle <= angle || angle <= postureInfo.endAngle)))
                {
                    if (DuelManager.Instance.Send(DuelEventCode.SendPosture, postureInfo.posture))
                        ChangePosture(postureInfo.posture);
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
