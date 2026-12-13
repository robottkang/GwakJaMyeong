using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine.SceneManagement;
using TMPro;

namespace Strategium
{
    public class ServerConnector : MonoBehaviourPunCallbacks
    {
        [SerializeField]
        private TextMeshProUGUI loadingButtonText;
        private bool triesEnteringLobby;

        public void JoinLobby()
        {
            if (triesEnteringLobby || !DeckRules.IsValid(Inventory.Codes)) return;

            triesEnteringLobby = true;
            loadingButtonText.text = "연결 중...";
            if (PhotonNetwork.IsConnectedAndReady)
            {
                EnterLobby();
                return;
            }

            if (!PhotonConnection.Connect()) ResetButton();
        }

        public override void OnConnectedToMaster()
        {
            if (triesEnteringLobby) EnterLobby();
        }

        private void EnterLobby()
        {
            if (!DeckRules.IsValid(Inventory.Codes))
            {
                ResetButton();
                return;
            }

            Room.DeckZoneController.SelectDeck(Inventory.Cards);
            if (PhotonNetwork.InLobby)
                OnJoinedLobby();
            else if (!PhotonNetwork.JoinLobby())
                ResetButton();
        }

        private void ResetButton()
        {
            triesEnteringLobby = false;
            loadingButtonText.text = "연결 오류 - 재시도";
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            if (triesEnteringLobby) ResetButton();
        }

        public override void OnJoinedLobby()
        {
            if (triesEnteringLobby) SceneManager.LoadScene("Lobby");
        }
    }
}
