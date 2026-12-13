using Card.Posture;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class ImageDisplay : MonoBehaviour, IInfoDisplay
    {
        [SerializeField]
        private Image guideImage;
        [SerializeField]
        private Sprite postureGuideSprite;

        public bool TrySetDisplayData(GameObject target)
        {
            return target.TryGetComponent(out PostureCard _);
        }

        public void DisplayInfo()
        {
            guideImage.sprite = postureGuideSprite;
        }

        public void SetActiveDisplay(bool value)
        {
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(value);
        }
    }
}
