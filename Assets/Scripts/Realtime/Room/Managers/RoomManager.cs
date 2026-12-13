using Card;
using Room.UI;
using Swordcraft;
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Room
{
    public class RoomManager : MonoBehaviour
    {
        [SerializeField]
        private DuelManager duel;
        [SerializeField]
        private ReadyButton ready;
        [SerializeField]
        private CardData[] cards;

        private GameConnection connection;
        private LocalDuel local;
        private ServerMessage latest;
        private int pending;
        private bool leaving;

        private void Start()
        {
            connection = FindObjectOfType<GameConnection>();
            duel.Initialize(cards, Submit);
            ready.Selected += Ready;
            if (connection == null || !connection.Online)
            {
                ready.Show("봇전 시작", true);
                return;
            }

            connection.Received += Receive;
            connection.StatusChanged += OnStatus;
            if (connection.Latest != null) Receive(connection.Latest);
            OnStatus(connection.ConnectionStatus);
        }

        private void Ready()
        {
            if (leaving) return;
            if (connection != null && connection.Online)
            {
                connection.Send(new ClientMessage { type = "Ready", ready = !latest.ready });
                return;
            }

            if (local != null) return;
            local = new LocalDuel(cards.Select(card => card.Definition).ToArray(),
                connection?.Deck ?? DeckValidator.StarterDeck, connection?.Difficulty ?? 1, Guid.NewGuid().GetHashCode());
            ShowLocal();
            StartCoroutine(PlayBot());
        }

        private IEnumerator PlayBot()
        {
            WaitForSecondsRealtime wait = new(0.55f);
            while (!leaving && duel.State.phase != "GameOver")
            {
                yield return wait;
                if (!leaving && local.PlayBot()) ShowLocal();
            }
        }

        private void ShowLocal()
        {
            Receive(new ServerMessage { type = "State", state = local.View() });
        }

        private void Submit(DuelCommand command)
        {
            if (leaving || pending != 0 || duel.State == null || duel.State.requestId == 0) return;
            command.requestId = duel.State.requestId;
            if (local != null)
            {
                if (local.Submit(command)) ShowLocal();
                else duel.Feedback("현재 선택할 수 없는 행동입니다.");
                return;
            }

            if (connection == null || !connection.Connected || latest.disconnected) return;
            pending = command.requestId;
            duel.Show(latest, false);
            connection.Send(new ClientMessage { type = "Play", matchId = latest.matchId, command = command });
        }

        private void Receive(ServerMessage message)
        {
            if (leaving) return;
            switch (message.type)
            {
                case "Room":
                    duel.UpdateClock(message);
                    latest = message;
                    ready.Show(message.players < 2 ? "상대 대기 중" : message.ready ? "준비 취소" : "준비", message.players == 2);
                    break;

                case "State":
                case "End":
                    if (message.type == "End" || message.state.phase == "GameOver")
                        FindObjectOfType<GameManager>()?.CancelConfirmation();

                    ready.gameObject.SetActive(false);
                    latest = message;
                    duel.UpdateClock(message);
                    if (pending != message.state.requestId) pending = 0;
                    duel.Show(message, pending == 0);
                    break;

                case "Error":
                    pending = 0;
                    if (latest?.type == "Room") Receive(latest);
                    else if (latest != null) duel.Show(latest, true);
                    duel.Feedback(message.message);
                    break;
            }
        }

        private void OnStatus(string status)
        {
            if (leaving || string.IsNullOrEmpty(status)) return;
            pending = 0;
            if (duel.State != null) duel.Show(latest, false);
            else ready.Show("재접속 중", false);
            duel.Connecting(status);
        }

        public void RequestLeave()
        {
            if (leaving) return;
            if (duel.State != null && duel.State.phase != "GameOver")
            {
                FindObjectOfType<GameManager>().ConfirmLeave(LeaveRoom);
                return;
            }

            LeaveRoom();
        }

        public void LeaveRoom()
        {
            if (leaving) return;
            leaving = true;
            if (connection == null) SceneManager.LoadScene("Strategium");
            else connection.Leave();
        }

        private void OnDestroy()
        {
            if (connection == null) return;
            connection.Received -= Receive;
            connection.StatusChanged -= OnStatus;
        }
    }
}
