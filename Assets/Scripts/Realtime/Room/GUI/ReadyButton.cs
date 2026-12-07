using Cysharp.Threading.Tasks;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using System.Threading;

namespace Room.UI
{
    public class ReadyButton : MonoBehaviourPunCallbacks
    {
        [SerializeField]
        private Button readyButton;
        [SerializeField]
        private TextMeshProUGUI readyButtonText;
        private CancellationTokenSource cts = new();

        private void Awake()
        {
            PhaseEventBus.Subscribe(Phase.Opening, () => DisappearButton(cts.Token).Forget());
        }

        private void Start()
        {
            try
            {
                switch (GameManager.Instance.PlayMode)
                {
                    case PlayMode.Solo:
                        readyButtonText.text = "Play";
                        readyButton.interactable = true;
                        break;
                    case PlayMode.Multi:
                        if (PhotonNetwork.CurrentRoom.PlayerCount == PhotonNetwork.CurrentRoom.MaxPlayers)
                        {
                            readyButtonText.text = "Ready";
                            readyButton.interactable = true;
                        }
                        else
                        {
                            readyButtonText.text = "Wait Player";
                            readyButton.interactable = false;
                        }
                        break;
                    default:
                        break;

                }
            }
            catch (Exception) when (GameManager.Instance.EnabledDebug)
            {
                readyButton.interactable = true;
                readyButtonText.text = "Ready(Debug)";
            }
            catch { }
        }

        private void OnDestroy()
        {
            cts.Cancel();
            cts.Dispose();
        }

        public void Ready()
        {
            try
            {
                switch (GameManager.Instance.PlayMode)
                {
                    case PlayMode.Solo:
                        PhaseManager.ChangeNextPhase();
                        break;
                    case PlayMode.Multi:
                        readyButton.interactable = false;

                        var properties = new ExitGames.Client.Photon.Hashtable
                        {
                            { "Ready" + PhotonNetwork.LocalPlayer.ActorNumber, true }
                        };
                        if (!PhotonNetwork.CurrentRoom.SetCustomProperties(properties))
                            readyButton.interactable = true;
                        break;
                    default:
                        break;
                }
            }
            catch (Exception) when (GameManager.Instance.EnabledDebug)
            {
                PhaseManager.ChangeNextPhase();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private async UniTask DisappearButton(CancellationToken token)
        {
            readyButtonText.text = "DUEL!";
            await UniTask.Delay(TimeSpan.FromSeconds(1), cancellationToken: token);
            await readyButton.GetComponent<CanvasGroup>().DOFade(0f, 0.5f)
            .OnComplete(() => readyButton.gameObject.SetActive(false))
            .WithCancellation(token);
        }

        public override void OnPlayerEnteredRoom(Player newPlayer)
        {
            readyButton.interactable = true;
            readyButton.GetComponent<CanvasGroup>().alpha = 1;
            readyButtonText.text = "Ready";
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (PhaseManager.CurrentPhase == Phase.PreGame)
            {
                readyButton.interactable = false;
                readyButtonText.text = "Wait Player";
            }
        }

        public override void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
        {
            if (PhaseManager.CurrentPhase != Phase.PreGame || PhotonNetwork.CurrentRoom.PlayerCount != 2) return;
            foreach (Player player in PhotonNetwork.PlayerList)
            {
                if (!PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey("Ready" + player.ActorNumber)) return;
            }

            PhaseManager.ChangeNextPhase();
        }
    }
}
