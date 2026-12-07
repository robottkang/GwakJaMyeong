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

            DuelManager.OnActionTokenChanged.AddListener(DisplayToken);
        }

        private void OnDestroy()
        {
            DuelManager.OnActionTokenChanged.RemoveListener(DisplayToken);
        }

        private void DisplayToken(UserType token)
        {
            bool playerTurn = token == PlayerController.Instance.SelfUserType;
            playerTurnDisplay.SetActive(playerTurn);
            opponentTurnDisplay.SetActive(!playerTurn);
        }
    }
}
