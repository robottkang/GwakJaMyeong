using UnityEngine;

namespace Room.UI
{
    public class ActionTokenIndicator : MonoBehaviour
    {
        [SerializeField]
        private GameObject playerTurnDisplay, opponentTurnDisplay;

        public void Show(bool active, bool playerFirst)
        {
            gameObject.SetActive(active);
            playerTurnDisplay.SetActive(active && playerFirst);
            opponentTurnDisplay.SetActive(active && !playerFirst);
        }
    }
}
