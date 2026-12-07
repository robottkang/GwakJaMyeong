using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using System.Threading;

namespace Room
{
    public class RoomManager : MonoBehaviourPunCallbacks
    {
        private static bool isReadyToPlay = false;
        public static bool IsReadyToPlay { get => isReadyToPlay; set => isReadyToPlay = value; }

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
            PhaseEventBus.Clear();

            if (PhotonNetwork.InRoom)
                PhotonNetwork.LeaveRoom();
            else
                OnDisconnected(DisconnectCause.ExceptionOnConnect);
        }

        public override void OnLeftRoom()
        {
            SceneManager.LoadScene("Lobby");
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (PhaseManager.CurrentPhase != Phase.PreGame)
            {
                LeaveRoom();
            }
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            PhaseEventBus.Clear();
            SceneManager.LoadScene(0);
        }
    }
}
