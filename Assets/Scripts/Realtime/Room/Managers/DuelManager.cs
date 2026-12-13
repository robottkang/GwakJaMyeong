using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Photon.Pun;
using Cysharp.Threading.Tasks;
using Card;
using Room.UI;

namespace Room
{
    public class DuelManager : MonoBehaviour, IOnEventCallback
    {
        public static DuelManager Instance { get; private set; }

        private bool hasOpponentCardActionCompleted = false;
        private int resolvedSlot = 0;
        private int opponentResolvedSlot = 0;
        public bool HasGameEnded { get; private set; }
        [SerializeField]
        private Timer uiTimer = null;
        [field:SerializeField]
        public UnityEvent OnWin { get; private set; } = new();
        [field:SerializeField]
        public UnityEvent OnLose { get; private set; } = new();
        [SerializeField, ReadOnly]
        private static UserType actionToken = UserType.None;
        public static UnityEvent<UserType> OnActionTokenChanged { get; } = new();
        public static bool IsInDuel { get; private set; } = false;
        public static int StrategyPlanOrder { get; private set; } = 0;
        public static UserType ActionToken
        {
            get => actionToken;
            private set
            {
                actionToken = value;
                OnActionTokenChanged.Invoke(value);
            }
        }

        private System.Threading.CancellationTokenSource ctsOnDestroy = new();

        private void Awake()
        {
            Instance = this;
            actionToken = UserType.None;
            StrategyPlanOrder = 0;
            IsInDuel = false;

            uiTimer.OnTimeout.AddListener(() =>
            {
                if (actionToken == PlayerController.Instance.SelfUserType)
                    EndGame(PlayerController.Instance);
                else
                    EndGame(OpponentController.Instance);
            });

            PhotonNetwork.AddCallbackTarget(this);
        }

        private void OnDestroy()
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            ctsOnDestroy.Cancel();
            ctsOnDestroy.Dispose();
        }

        public static void ResetStrategyPlans()
        {
            StrategyPlanOrder = 0;
            OpponentController.Instance.IsReadyPlanCard = false;
            PlayerController.Instance.IsReadyPlanCard = false;
        }

        public static void SetPlayerActionToken(UserType actionToken)
        {
            if (PhotonNetwork.InRoom)
            {
                PhotonNetwork.RaiseEvent((byte)DuelEventCode.SetActionToken, (int)actionToken,
                    RaiseEventOptions.Default, SendOptions.SendReliable);
            }
            // player
            ActionToken = actionToken;
        }

        public static void TurnOverActionToken()
        {
            SetPlayerActionToken(ActionToken.GetOpponent());
        }

        public static void SwapActionToken()
        {
            ActionToken = ActionToken.GetOpponent();
        }

        public async UniTask StartDuel()
        {
            IsInDuel = true;
            for (int i = 0; i < 3; i++)
            {
                UserType firstUser = ActionToken;
                bool playerFirst = firstUser == PlayerController.Instance.SelfUserType;
                if (!playerFirst) await WaitForOpponent();

                ActionToken = PlayerController.Instance.SelfUserType;
                PlayerController.Instance.PlanCardController.SelectDeployment(PlayerController.Instance.CurrentCard);
                await UniTask.WaitUntil(() => !PlayerController.Instance.PlanCardController.IsSelecting &&
                    !FieldController.IsChangingAnyPosture, cancellationToken: ctsOnDestroy.Token);
                CompleteCardAction();

                if (playerFirst) await WaitForOpponent();
                ActionToken = firstUser;

                if (playerFirst)
                    await CalculateCard(PlayerController.Instance.CurrentCard, OpponentController.Instance.CurrentCard);
                else
                    await CalculateCard(OpponentController.Instance.CurrentCard, PlayerController.Instance.CurrentCard);

                ctsOnDestroy.Token.ThrowIfCancellationRequested();
                StrategyPlanOrder++;
                hasOpponentCardActionCompleted = false;
                if (PhotonNetwork.InRoom)
                {
                    resolvedSlot++;
                    new RaiseEventData<int>(OpponentController.Instance.SelfUserType, resolvedSlot)
                        .RaiseDuelEvent(DuelEventCode.ResolvedSlot);
                    await UniTask.WaitUntil(() => opponentResolvedSlot >= resolvedSlot, cancellationToken: ctsOnDestroy.Token);
                }
            }

            SwapActionToken();

            IsInDuel = false;
        }

        private async UniTask WaitForOpponent()
        {
            ActionToken = OpponentController.Instance.SelfUserType;
            await UniTask.WaitUntil(() => hasOpponentCardActionCompleted &&
                !FieldController.IsChangingAnyPosture, cancellationToken: ctsOnDestroy.Token);
        }

        private async UniTask CalculateCard(PlanCard attacker, PlanCard defender)
        {
            Debug.Log($"{attacker.OwnerFieldCtrl}: {attacker.CardData.ThisCardCode}\n{defender.OwnerFieldCtrl}: {defender.CardData.ThisCardCode}");

            System.Func<UniTask>[] cardActionOrder = new System.Func<UniTask>[]
            {
                attacker.ClashStart,
                defender.ClashStart,
                attacker.Clash,
                defender.Clash,
                attacker.ClashEnd,
                defender.ClashEnd
            };

            foreach (var action in cardActionOrder)
            {
                ctsOnDestroy.Token.ThrowIfCancellationRequested();
                await action();
                ctsOnDestroy.Token.ThrowIfCancellationRequested();
                await UniTask.WaitUntil(() => !FieldController.IsChangingAnyPosture, cancellationToken: ctsOnDestroy.Token);
            }
        }

        private void CompleteCardAction()
        {
            if (PhotonNetwork.InRoom)
            {
                new RaiseEventData<bool>(OpponentController.Instance.SelfUserType, true).RaiseDuelEvent(DuelEventCode.CompleteCardAction);
            }
        }

        public void EndGame(FieldController loser)
        {
            if (HasGameEnded) return;

            HasGameEnded = true;
            IsInDuel = false;
            uiTimer.StopTimer();
            ctsOnDestroy.Cancel();
            PhaseManager.CurrentPhase = Phase.GameOver;

            if (loser is PlayerController)
            {
                // Display lose
                Debug.Log("You Lose");
                OnLose.Invoke();
            }
            else
            {
                // Display win
                Debug.Log("You Win");
                OnWin.Invoke();
            }
        }

        public void OnEvent(EventData photonEvent)
        {
            if (HasGameEnded) return;

            if (photonEvent.IsEventCodeEqual(DuelEventCode.ResolvedSlot))
            {
                opponentResolvedSlot = photonEvent.ConvertEventData<int>().content;
            }
            if (photonEvent.IsEventCodeEqual(DuelEventCode.SetActionToken))
            {
                ActionToken = (UserType)(int)photonEvent.CustomData;
            }
            if (photonEvent.IsEventCodeEqual(DuelEventCode.CompleteCardAction))
            {
                hasOpponentCardActionCompleted = true;
            }
        }
    }
}
