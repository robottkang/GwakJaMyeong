using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Room.UI
{
    public class ActionTokenIndicator : MonoBehaviour
    {
        [SerializeField]
        private GameObject playerTurnDisplay, opponentTurnDisplay;
        private TextMeshProUGUI label;

        private void Awake()
        {
            var rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(76, 29);
            var background = GetComponent<Image>();
            background.color = new Color32(23, 29, 36, 255);
            background.raycastTarget = false;
            playerTurnDisplay.SetActive(false);
            opponentTurnDisplay.SetActive(false);

            label = new GameObject("Lead", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(transform, false);
            label.rectTransform.sizeDelta = rect.sizeDelta;
            label.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
            label.fontSize = 14;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
        }

        public void Show(bool active, bool playerFirst)
        {
            gameObject.SetActive(active);
            if (!active) return;
            label.color = playerFirst ? new Color32(154, 235, 215, 255) : new Color32(255, 211, 138, 255);
            label.text = playerFirst ? "내 선공" : "상대 선공";
        }
    }
}
