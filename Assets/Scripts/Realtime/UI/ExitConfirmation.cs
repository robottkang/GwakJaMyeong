using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UI
{
    public class ExitConfirmation : MonoBehaviour
    {
        [SerializeField] private TMP_Text questionLabel;
        [SerializeField] private TMP_Text acceptLabel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button acceptButton;

        public void Show(string question, string accept, UnityAction onCancel, UnityAction onAccept)
        {
            questionLabel.text = question;
            acceptLabel.text = accept;
            cancelButton.onClick.AddListener(onCancel);
            acceptButton.onClick.AddListener(onAccept);
        }
    }
}
