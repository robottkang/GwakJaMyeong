using Cysharp.Threading.Tasks;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Room
{
    public class PhaseManager : MonoBehaviour
    {
        private static UniTask phaseChangingTask = new();
        private CancellationTokenSource cts = new();
        
        private static Phase currentPhase = Phase.PreGame;
        private static int turnCount = 1;

        public static Phase CurrentPhase
        {
            get => currentPhase;
            set
            {
                currentPhase = value;
#if UNITY_EDITOR
                Debug.Log($"--- Current Phase: {currentPhase} ---");
#endif
                PhaseEventBus.Publish(currentPhase);
            }
        }
        public static int TurnCount => turnCount;


        private void Awake()
        {
            currentPhase = Phase.PreGame;
            turnCount = 1;
            PhaseEventBus.Subscribe(Phase.Opening, () => phaseChangingTask = HandleOpeningPhase(cts.Token));
            PhaseEventBus.Subscribe(Phase.Draw, () => CurrentPhase = Phase.StrategyPlan);
            PhaseEventBus.Subscribe(Phase.StrategyPlan, () => phaseChangingTask = StrategyPlanPhase(cts.Token));
            PhaseEventBus.Subscribe(Phase.Duel, () => phaseChangingTask = DuelPhase(cts.Token));
            PhaseEventBus.Subscribe(Phase.End, () => CurrentPhase = Phase.Draw);
            PhaseEventBus.Subscribe(Phase.End, () => turnCount++);
        }

        private void OnDestroy()
        {
            cts.Cancel();
            cts.Dispose();
        }

        public static void ChangeNextPhase()
        {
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
            //phaseChangingTask = CurrentPhase switch
            //{
            //    Phase.BeforeStart => BeforeStartPhase(cts.Token),
            //    Phase.Launch => LaunchPhase(cts.Token),
            //    Phase.Draw => DrawPhase(cts.Token),
            //    Phase.StrategyPlan => StrategyPlanPhase(cts.Token),
            //    Phase.Duel => DuelPhase(cts.Token),
            //    Phase.End => EndPhase(cts.Token),
            //    _ => UniTask.Create(() => throw new NotImplementedException()),
            //};
        }

        private void CancelPhaseChanging()
        {
            cts.Cancel();
            cts = new();
            phaseChangingTask = UniTask.CompletedTask;
        }

        #region OpeningPhase
        private async UniTask HandleOpeningPhase(CancellationToken token)
        {
            UniTask playerPostureSelecting = UniTask.Create(async () =>
            {
                PlayerController.Instance.PostureCtrl.SelectPosture();
                await UniTask.WaitUntil(() => !PlayerController.Instance.PostureCtrl.IsPostureChanging, cancellationToken: token);
            });
            UniTask opponentPostureSelecting = UniTask.Create(async () =>
            {
                OpponentController.Instance.PostureCtrl.SelectPosture();
                await UniTask.WaitUntil(() => !OpponentController.Instance.PostureCtrl.IsPostureChanging, cancellationToken: token);
            });

            await ExecuteCoinToss();

            bool isPlayerTurn = DuelManager.ActionToken == PlayerController.Instance.SelfUserType;
            if (isPlayerTurn)
            {
                await playerPostureSelecting;
                DuelManager.SwapActionToken();
                await opponentPostureSelecting;
                DuelManager.SwapActionToken();
            }
            else
            {
                await opponentPostureSelecting;
                DuelManager.SwapActionToken();
                await playerPostureSelecting;
                DuelManager.SwapActionToken();
            }

            CurrentPhase = Phase.StrategyPlan;
        }

        public async UniTask ExecuteCoinToss()
        {
            if (PhotonNetwork.IsMasterClient || GameManager.Instance.PlayMode == PlayMode.Solo)
            {
                UserType coin = (UserType)UnityEngine.Random.Range(1, 3);

                DuelManager.SetPlayerActionToken(coin);
                Debug.Log($"Coin Toss: {(coin == PlayerController.Instance.SelfUserType ? "mine" : "opponent")}({PlayerController.Instance.SelfUserType})");
            }

            await UniTask.WaitUntil(() => PlayerController.Instance.SelfUserType != UserType.None);
        }
        /*
        public async UniTask ChooseOpeningPosture(CancellationToken token)
        {
            OpponentController.Instance.PostureCtrl.SelectPosture();
            await UniTask.WaitUntil(() => DuelManager.ActionToken == UserType.Player, cancellationToken: token);

            PlayerController.Instance.PostureCtrl.SelectPosture();
            await UniTask.WaitUntil(() => !PlayerController.Instance.PostureCtrl.IsPostureChanging, cancellationToken: token);
            DuelManager.TurnOverActionToken();
            await UniTask.WaitUntil(() => !OpponentController.Instance.PostureCtrl.IsPostureChanging, cancellationToken: token);
        }*/
        #endregion

        #region DrawPhase
        #endregion

        #region StrategyPlanPhase
        private async UniTask StrategyPlanPhase(CancellationToken token)
        {
            DuelManager.ResetStrategyPlans();
            await UniTask.WaitUntil(() => 
            PlayerController.Instance.IsReadyPlanCard && OpponentController.Instance.IsReadyPlanCard, cancellationToken: token);

            CurrentPhase = Phase.Duel;
        }
        #endregion

        #region DuelPhase
        private async UniTask DuelPhase(CancellationToken token)
        {
            await DuelManager.Instance.StartDuel();

            CurrentPhase = Phase.End;
        }
        #endregion

        #region EndPhase
        #endregion
    }

    public enum Phase
    {
        PreGame,
        Opening,
        Draw,
        StrategyPlan,
        Duel,
        End,
    }
}
