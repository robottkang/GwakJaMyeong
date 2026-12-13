using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Room.UI
{
    public class ReadyButton : MonoBehaviour
    {
        [SerializeField]
        private Button readyButton;
        [SerializeField]
        private TextMeshProUGUI readyButtonText;
        public event System.Action Selected;

        public void Show(string label, bool enabled)
        {
            gameObject.SetActive(true);
            readyButtonText.text = label;
            readyButton.interactable = enabled;
        }

        public void Ready()
        {
            if (!readyButton.interactable) return;
            readyButton.interactable = false;
            Selected?.Invoke();
        }
    }
}
