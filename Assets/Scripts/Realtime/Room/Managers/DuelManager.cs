using Card;
using Room.UI;
using Swordcraft;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Room
{
    // 이 씬에 표시할 수 있는 한 좌석의 정보만 받는다.
    public class DuelManager : MonoBehaviour
    {
        [SerializeField]
        private Timer uiTimer;
        [SerializeField]
        private PlayerController player;
        [SerializeField]
        private OpponentController opponent;
        [SerializeField]
        private ObjectPool cardPool;
        [SerializeField]
        private HandManager hand;
        [SerializeField]
        private CardsConfirmButton confirm;
        [SerializeField]
        private ActionTokenIndicator lead;
        [field:SerializeField]
        public UnityEvent OnWin { get; private set; } = new();
        [field:SerializeField]
        public UnityEvent OnLose { get; private set; } = new();

        private DuelDisplay display;
        public DuelSnapshot State { get; private set; }
        private bool finished;

        public void Initialize(CardData[] assets, Action<DuelCommand> submit)
        {
            Dictionary<string, CardData> cards = assets.ToDictionary(card => card.ThisCardCode.ToString());
            display = DuelDisplay.Create(player, opponent, cards);
            hand.Initialize(player, cards);
            player.Initialize(cardPool, cards);
            opponent.Initialize(cardPool, cards);
            player.Bind(display);
            player.Selected += submit;
            confirm.Initialize(player);
            lead.Show(false, false);
            uiTimer.StopTimer();
        }

        public void Show(ServerMessage message, bool interactive)
        {
            if (finished) return;

            State = message.state;
            bool end = State.phase == "GameOver" || message.type == "End";
            bool enabled = !end && interactive && !message.disconnected;
            player.Render(State, enabled);
            opponent.Show(State.opponent, 0, false);
            lead.Show(!end, State.first == State.seat);
            confirm.Show(player.CanPlan);
            display.Show(State);

            if (!end) return;

            finished = true;
            if (State.winner == State.seat) OnWin.Invoke();
            else if (State.winner != 0) OnLose.Invoke();
            else uiTimer.ShowMessage(message.message);
        }

        public void UpdateClock(ServerMessage message)
        {
            if (finished) return;
            if (message.seconds > 0 && message.type != "End") uiTimer.StartTimer(message.seconds);
            else uiTimer.StopTimer();

            display.Status(message.disconnected ? "상대와 연결이 끊겼습니다. 재접속을 기다립니다." : string.Empty);
        }

        public void Connecting(string message)
        {
            if (finished) return;
            uiTimer.StopTimer();
            display.Status(message);
        }

        public void Feedback(string text)
        {
            if (!finished) display.Feedback(text);
        }

        private void OnDestroy()
        {
            if (display != null) Destroy(display.gameObject);
        }
    }
}
