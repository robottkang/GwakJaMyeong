using Card.Posture;
using UnityEngine;

namespace Room
{
    public abstract class PostureController : MonoBehaviour
    {
        [SerializeField]
        protected PostureCard postureCard;
        private PostureType available;

        public PostureType CurrentPosture => postureCard.CurrentPosture;
        public bool IsPostureChanging => available != PostureType.None;
        public event System.Action<PostureType> Selected;

        public void Show(int posture, int mask)
        {
            if (posture != 0 && CurrentPosture != (PostureType)posture)
                postureCard.CurrentPosture = (PostureType)posture;

            available = (PostureType)mask;
            UpdatePostureInfos();
        }

        public bool CanChoose(PostureType posture) => (available & posture) != 0;
        public void Choose(PostureType posture)
        {
            if (CanChoose(posture)) Selected?.Invoke(posture);
        }

        protected virtual void UpdatePostureInfos() { }
    }
}
