using UnityEngine;

namespace Room.UI
{
    public class ActionTokenIndicator : MonoBehaviour
    {
        [SerializeField]
        private GameObject playerTurnDisplay;
        [SerializeField]
        private GameObject opponentTurnDisplay;

        private void Start()
        {
            playerTurnDisplay.SetActive(false);
            opponentTurnDisplay.SetActive(false);

            DuelManager.Instance.OnActionTokenChanged.AddListener(DisplayToken);
        }

        private void OnDestroy()
        {
            if (DuelManager.Instance != null)
                DuelManager.Instance.OnActionTokenChanged.RemoveListener(DisplayToken);
        }

        private void DisplayToken(UserType token)
        {
            bool playerTurn = token == PlayerController.Instance.SelfUserType;
            playerTurnDisplay.SetActive(playerTurn);
            opponentTurnDisplay.SetActive(!playerTurn);
        }
    }
}
