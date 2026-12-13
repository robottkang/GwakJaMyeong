using System;
using System.Collections.Generic;
using System.Linq;
using Card.Posture;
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

        private readonly RaiseEventHelper events = new();
        private readonly System.Threading.CancellationTokenSource ctsOnDestroy = new();
        private FieldController defeatedPlayer;

        public DuelState State { get; } = new();
        public bool IsOnline { get; private set; }
        public bool HasLethalDamage => defeatedPlayer != null;
        public bool HasGameEnded => State.HasGameEnded;
        [SerializeField]
        private Timer uiTimer = null;
        [field:SerializeField]
        public UnityEvent OnWin { get; private set; } = new();
        [field:SerializeField]
        public UnityEvent OnLose { get; private set; } = new();
        public UnityEvent<UserType> OnActionTokenChanged { get; } = new();
        public static bool IsInDuel
        {
            get => Instance != null && Instance.State.IsInDuel;
            private set => Instance.State.IsInDuel = value;
        }
        public static int StrategyPlanOrder
        {
            get => Instance == null ? 0 : Instance.State.StrategyPlanOrder;
            private set => Instance.State.StrategyPlanOrder = value;
        }
        public static UserType ActionToken
        {
            get => Instance == null ? UserType.None : Instance.State.ActionToken;
            private set
            {
                Instance.State.ActionToken = value;
                Instance.OnActionTokenChanged.Invoke(value);
            }
        }

        private void Awake()
        {
            Instance = this;
            IsOnline = PhotonNetwork.InRoom;

            uiTimer.OnTimeout.AddListener(() => AbortGame("Time expired."));
            PhotonNetwork.AddCallbackTarget(this);
        }

        private void Start()
        {
            DuelDisplay.Create();
        }

        private void OnDestroy()
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            ctsOnDestroy.Cancel();
            ctsOnDestroy.Dispose();
            OnActionTokenChanged.RemoveAllListeners();
            if (Instance == this) Instance = null;
        }

        public static void ResetStrategyPlans()
        {
            StrategyPlanOrder = 0;
            OpponentController.Instance.IsReadyPlanCard = false;
            PlayerController.Instance.IsReadyPlanCard = false;
        }

        public static void SetPlayerActionToken(UserType actionToken)
        {
            ActionToken = actionToken;
        }

        public static void SwapActionToken()
        {
            ActionToken = ActionToken.GetOpponent();
        }

        public async UniTask WaitFor(Func<bool> ready)
        {
            var token = ctsOnDestroy.Token;
            token.ThrowIfCancellationRequested();
            if (ready()) return;

            uiTimer.StartTimer(60f);
            try
            {
                await UniTask.WaitUntil(ready, cancellationToken: token);
                token.ThrowIfCancellationRequested();
            }
            finally
            {
                if (uiTimer != null) uiTimer.StopTimer();
            }
        }

        public UniTask WaitForPostures()
        {
            return WaitFor(() =>
            {
                PostureController opponent = OpponentController.Instance.PostureCtrl;
                if (IsOnline && opponent.IsPostureChanging && TryReceive(DuelEventCode.SendPosture, out PostureType posture))
                {
                    if (!opponent.CanChoose(posture))
                        throw new InvalidOperationException("Invalid posture.");

                    opponent.ChangePosture(posture);
                }

                return !FieldController.IsChangingAnyPosture;
            });
        }

        public async UniTask StartDuel()
        {
            IsInDuel = true;
            for (int i = 0; i < PlayerController.Instance.StrategyPlans.Length; i++)
            {
                StrategyPlanOrder = i;
                FieldController first = ActionToken == PlayerController.Instance.SelfUserType ?
                    PlayerController.Instance : OpponentController.Instance;
                FieldController second = first.OpponentField;
                DuelDisplay.Log($"[{first.DisplayName}] 선공");

                await DeployCard(first);
                await DeployCard(second);
                ActionToken = first.SelfUserType;

                // 꺾기와 복사 효과가 끝난 뒤 맨 위에 놓인 카드로 합을 진행한다.
                await ResolveClash(first.CurrentCard, second.CurrentCard);
                if (HasGameEnded) return;
                if (IsOnline) await CheckResult();
                if (HasLethalDamage)
                {
                    EndGame(defeatedPlayer);
                    return;
                }
            }

            SwapActionToken();
            IsInDuel = false;
        }

        private async UniTask DeployCard(FieldController field)
        {
            ActionToken = field.SelfUserType;
            if (field is PlayerController player)
            {
                player.PlanCardController.SelectDeployment(player.CurrentCard);
                await WaitFor(() => !player.PlanCardController.IsSelecting);
            }
            else if (IsOnline)
            {
                CardPlay play = null;
                await WaitFor(() => TryReceive(DuelEventCode.SetCardDeployment, out play));
                OpponentController.Instance.ApplyDeployment(play);
            }
            else
            {
                await WaitFor(() => field.CurrentCard.CurrentDeployment != CardDeployment.Placed);
            }

            await WaitForPostures();
        }

        public async UniTask ResolveClash(PlanCard first, PlanCard second)
        {
            Func<UniTask>[] cardActionOrder =
            {
                first.ClashStart,
                second.ClashStart,
                first.CalculateDamage,
                second.CalculateDamage,
                first.Clash,
                second.Clash,
                first.ClashEnd,
                second.ClashEnd
            };

            foreach (var action in cardActionOrder)
            {
                if (HasGameEnded || HasLethalDamage) return;
                await action();
                if (HasGameEnded || HasLethalDamage) return;
                await WaitForPostures();
            }
        }

        private async UniTask CheckResult()
        {
            // 두 클라이언트가 같은 순서로 공개된 정보만 비교한다.
            FieldController player1 = PlayerController.Instance.SelfUserType == UserType.Player1 ?
                PlayerController.Instance : OpponentController.Instance;
            List<int> result = new() { (int)ActionToken };
            AddFieldResult(result, player1);
            AddFieldResult(result, player1.OpponentField);

            if (!Send(DuelEventCode.ResolvedSlot, result.ToArray()))
                throw new OperationCanceledException();

            int[] other = null;
            await WaitFor(() => TryReceive(DuelEventCode.ResolvedSlot, out other));
            if (other == null || !result.SequenceEqual(other))
                throw new InvalidOperationException("Clash results do not match.");
        }

        private void AddFieldResult(List<int> result, FieldController field)
        {
            result.Add(field.Hp);
            result.Add((int)field.PostureCtrl.CurrentPosture);
            for (int i = StrategyPlanOrder; i < field.StrategyPlans.Length; i++)
            {
                PlanCard card = field.GetCard(i);
                result.Add((int)card.CurrentDeployment);
                result.Add(card.CurrentDeployment == CardDeployment.Opened ? (int)card.CardData.ThisCardCode : -1);
                result.Add(card.Disabled ? 1 : 0);
                result.Add(card.Invalidated ? 1 : 0);
                result.Add(card.CanInvalidate ? 1 : 0);
                result.Add(card.CanTurn ? 1 : 0);
                result.Add(card.DamageBuff);
                result.Add(card.DamageDebuff);
                result.Add(card.StabBuff);
            }
        }

        public void OnLethalDamage(FieldController loser)
        {
            // 온라인에서는 마지막 합까지 서로 확인한 다음 승패를 표시한다.
            defeatedPlayer = loser;
            if (!IsOnline || !IsInDuel) EndGame(loser);
        }

        public void EndGame(FieldController loser)
        {
            if (HasGameEnded) return;
            StopDuel();

            if (loser is PlayerController)
                OnLose.Invoke();
            else
                OnWin.Invoke();
        }

        private void StopDuel()
        {
            IsInDuel = false;
            uiTimer.StopTimer();
            ctsOnDestroy.Cancel();
            PlayerController.Instance.PostureCtrl.CancelSelection();
            OpponentController.Instance.PostureCtrl.CancelSelection();
            PhaseManager.CurrentPhase = Phase.GameOver;
            PhaseEventBus.Clear();
        }

        public void AbortGame(string message, bool notifyOpponent = true)
        {
            if (HasGameEnded) return;
            StopDuel();
            uiTimer.ShowMessage(message);

            if (notifyOpponent && IsOnline && PhotonNetwork.InRoom)
                PhotonNetwork.RaiseEvent((byte)DuelEventCode.Abort, null, RaiseEventOptions.Default, SendOptions.SendReliable);
        }

        public bool Send<T>(DuelEventCode code, T content)
        {
            if (HasGameEnded) return false;
            if (!IsOnline) return true;
            if (PhotonNetwork.InRoom && events.RaiseDuelEvent(code, PhaseManager.TurnCount, StrategyPlanOrder, content))
                return true;

            AbortGame("Could not send a move.");
            return false;
        }

        public bool TryReceive<T>(DuelEventCode code, out T content)
        {
            return events.TryReceive(code, PhaseManager.TurnCount, StrategyPlanOrder, out content);
        }

        public void OnEvent(EventData photonEvent)
        {
            if (!IsOnline || HasGameEnded || !PhotonNetwork.InRoom || photonEvent.Code > (byte)DuelEventCode.Abort) return;
            Player sender = PhotonNetwork.CurrentRoom.GetPlayer(photonEvent.Sender);
            if (sender == null || sender.IsLocal) return;

            DuelEventCode code = (DuelEventCode)photonEvent.Code;
            if (code == DuelEventCode.Abort)
            {
                AbortGame("Opponent stopped the match.", false);
                return;
            }

            try
            {
                if (!Enum.IsDefined(typeof(DuelEventCode), code) || !events.Enqueue(code, photonEvent.CustomData as string))
                    AbortGame("Unexpected move.");
            }
            catch (ArgumentException)
            {
                AbortGame("Invalid move data.");
            }
        }
    }
}
