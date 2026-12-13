using Cysharp.Threading.Tasks;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System;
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
        private readonly CancellationTokenSource cts = new();
        private int waitingFor;

        private void Awake()
        {
            PhaseEventBus.Subscribe(Phase.GameOver, () => readyButton.gameObject.SetActive(false));
            PhaseEventBus.Subscribe(Phase.Opening, () => DisappearButton(cts.Token).Forget());
        }

        private void Start()
        {
            if (PhotonNetwork.InRoom)
            {
                SetReadyButton(PhotonNetwork.CurrentRoom.PlayerCount == 2);
            }
            else
            {
                readyButtonText.text = "Play";
                readyButton.interactable = GameManager.Instance.EnabledDebug || GameManager.Instance.PlayMode == PlayMode.Solo;
            }
        }

        private void OnDestroy()
        {
            cts.Cancel();
            cts.Dispose();
        }

        private void SetReadyButton(bool canStart)
        {
            waitingFor = 0;
            readyButton.interactable = canStart;
            readyButtonText.text = canStart ? "Ready" : "Wait Player";
        }

        public void Ready()
        {
            if (!readyButton.interactable || PhaseManager.CurrentPhase != Phase.PreGame) return;
            if (!DuelManager.Instance.IsOnline)
            {
                PhaseManager.ChangeNextPhase();
                return;
            }
            if (!PhotonNetwork.InRoom || PhotonNetwork.PlayerListOthers.Length != 1) return;

            int opponent = PhotonNetwork.PlayerListOthers[0].ActorNumber;
            int player = PhotonNetwork.LocalPlayer.ActorNumber;
            // 대기 중 상대가 나간 뒤 새로 들어온 플레이어에게 이전 준비 상태를 적용하지 않는다.
            var properties = new Hashtable { { "Ready" + player, opponent } };
            if (!PhotonNetwork.CurrentRoom.SetCustomProperties(properties)) return;

            waitingFor = opponent;
            readyButton.interactable = false;
            readyButtonText.text = "Waiting";
            WaitForOpponent(player, opponent).Forget();
        }

        private async UniTask WaitForOpponent(int player, int opponent)
        {
            string playerKey = "Ready" + player;
            string opponentKey = "Ready" + opponent;
            await DuelManager.Instance.WaitFor(() =>
            {
                if (waitingFor != opponent || !PhotonNetwork.InRoom) return true;

                Hashtable properties = PhotonNetwork.CurrentRoom.CustomProperties;
                return Equals(properties[playerKey], opponent) && Equals(properties[opponentKey], player);
            });

            if (waitingFor == opponent && PhotonNetwork.InRoom && PhaseManager.CurrentPhase == Phase.PreGame)
                PhaseManager.ChangeNextPhase();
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
            if (PhaseManager.CurrentPhase == Phase.PreGame)
                SetReadyButton(true);
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (PhaseManager.CurrentPhase == Phase.PreGame)
                SetReadyButton(false);
        }
    }
}
