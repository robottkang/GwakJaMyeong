using Cysharp.Threading.Tasks;
using Photon.Pun;
using System;
using UnityEngine;

namespace Room
{
    public class PhaseManager : MonoBehaviour
    {
        private static DuelState State => DuelManager.Instance.State;

        public static Phase CurrentPhase
        {
            get => DuelManager.Instance == null ? Phase.PreGame : State.CurrentPhase;
            set
            {
                if (State.CurrentPhase == Phase.GameOver) return;
                State.CurrentPhase = value;
#if UNITY_EDITOR
                Debug.Log($"--- Current Phase: {State.CurrentPhase} ---");
#endif
                PhaseEventBus.Publish(State.CurrentPhase);
                if (value == Phase.End)
                {
                    State.TurnCount++;
                    CurrentPhase = Phase.Draw;
                }
                else if (value == Phase.Draw)
                {
                    CurrentPhase = Phase.StrategyPlan;
                }
            }
        }
        public static int TurnCount => DuelManager.Instance == null ? 1 : State.TurnCount;


        private void Awake()
        {
            PhaseEventBus.Subscribe(Phase.Opening, () => HandleOpeningPhase().Forget(HandleFailure));
            PhaseEventBus.Subscribe(Phase.StrategyPlan, () => StrategyPlanPhase().Forget(HandleFailure));
            PhaseEventBus.Subscribe(Phase.Duel, () => DuelPhase().Forget(HandleFailure));
        }

        private void OnDestroy()
        {
            PhaseEventBus.Clear();
        }

        private void HandleFailure(Exception exception)
        {
            if (exception is OperationCanceledException || this == null) return;

            Debug.LogWarning($"Duel stopped in {CurrentPhase}, turn {TurnCount}, slot {DuelManager.StrategyPlanOrder}: {exception.GetType().Name}");
            DuelManager.Instance.AbortGame("Match out of sync.");
        }

        public static void ChangeNextPhase()
        {
            if (CurrentPhase == Phase.GameOver) return;
            CurrentPhase = CurrentPhase switch
            {
                Phase.PreGame => Phase.Opening,
                Phase.Opening => Phase.StrategyPlan,
                Phase.Draw => Phase.StrategyPlan,
                Phase.StrategyPlan => Phase.Duel,
                Phase.Duel => Phase.End,
                Phase.End => Phase.Draw,
                _ => throw new NotImplementedException(),
            };
        }

        private async UniTask HandleOpeningPhase()
        {
            DuelManager duel = DuelManager.Instance;
            if (duel.IsOnline && PhotonNetwork.IsMasterClient)
                PhotonNetwork.CurrentRoom.IsOpen = false;

            await ExecuteCoinToss();
            bool playerFirst = DuelManager.ActionToken == PlayerController.Instance.SelfUserType;
            PostureController player = PlayerController.Instance.PostureCtrl;
            PostureController opponent = OpponentController.Instance.PostureCtrl;

            (playerFirst ? player : opponent).SelectPosture();
            await duel.WaitForPostures();
            DuelManager.SwapActionToken();
            (playerFirst ? opponent : player).SelectPosture();
            await duel.WaitForPostures();
            DuelManager.SwapActionToken();
            CurrentPhase = Phase.StrategyPlan;
        }

        public async UniTask ExecuteCoinToss()
        {
            DuelManager duel = DuelManager.Instance;
            UserType coin = UserType.None;
            if (!duel.IsOnline || PhotonNetwork.IsMasterClient)
            {
                coin = (UserType)UnityEngine.Random.Range(1, 3);
                if (!duel.Send(DuelEventCode.SetActionToken, coin)) throw new OperationCanceledException();
            }
            else
            {
                await duel.WaitFor(() => duel.TryReceive(DuelEventCode.SetActionToken, out coin));
                if (coin != UserType.Player1 && coin != UserType.Player2)
                    throw new InvalidOperationException("Invalid action token.");
            }

            DuelManager.SetPlayerActionToken(coin);
        }

        private async UniTask StrategyPlanPhase()
        {
            DuelManager.ResetStrategyPlans();
            DuelManager duel = DuelManager.Instance;
            OpponentController opponent = OpponentController.Instance;
            await duel.WaitFor(() =>
            {
                if (duel.IsOnline && !opponent.IsReadyPlanCard &&
                    duel.TryReceive(DuelEventCode.ConfirmPlan, out string[] hashes))
                    opponent.PlacePlanCards(hashes);

                return PlayerController.Instance.IsReadyPlanCard && opponent.IsReadyPlanCard;
            });

            CurrentPhase = Phase.Duel;
        }

        private async UniTask DuelPhase()
        {
            await DuelManager.Instance.StartDuel();
            if (!DuelManager.Instance.HasGameEnded)
                CurrentPhase = Phase.End;
        }
    }

    public enum Phase
    {
        PreGame,
        Opening,
        Draw,
        StrategyPlan,
        Duel,
        End,
        GameOver,
    }
}
