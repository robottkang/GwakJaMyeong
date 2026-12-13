using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;

namespace Room
{
    public class RoomManager : MonoBehaviourPunCallbacks
    {
        private void Start()
        {
#if UNITY_EDITOR
            if (PhotonNetwork.InRoom)
                Debug.Log(PhotonNetwork.CurrentRoom.ToString());
            else if (GameManager.Instance.EnabledDebug)
                Debug.Log("Debug mode");
#endif
            if (!GameManager.Instance.EnabledDebug && !PhotonNetwork.IsConnected)
            {
                SceneManager.LoadScene(0);
                return;
            }

            AssignUserType();
        }

        private void AssignUserType()
        {
            UserType userType = PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient ? UserType.Player2 : UserType.Player1;
            PlayerController.Instance.SetUserType(userType);
            OpponentController.Instance.SetUserType(userType.GetOpponent());
        }

        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            if (PhaseManager.CurrentPhase == Phase.PreGame) AssignUserType();
        }

        public void LeaveRoom()
        {
            if (PhaseManager.CurrentPhase != Phase.PreGame)
                DuelManager.Instance.AbortGame("Left the room.");

            if (!PhotonNetwork.InRoom || !PhotonNetwork.LeaveRoom())
                SceneManager.LoadScene(0);
        }

        public override void OnLeftRoom()
        {
            SceneManager.LoadScene("Lobby");
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (PhaseManager.CurrentPhase != Phase.PreGame)
                DuelManager.Instance.AbortGame("Opponent left the room.", false);
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            if (PhaseManager.CurrentPhase != Phase.PreGame)
                DuelManager.Instance.AbortGame("Disconnected.", false);
            else
                SceneManager.LoadScene(0);
        }
    }
}
