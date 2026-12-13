using Card.Posture;
using Room.UI;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Room;
using System;
using UnityEngine;

namespace Card
{
    [Serializable]
    public class PlanCard : MonoBehaviour
    {
        [SerializeField]
        private SpriteRenderer cardSprite;
        [SerializeField]
        private SpriteRenderer backgroundSprite;
        [SerializeField, ReadOnly]
        private CardData cardData;
        [SerializeField, ReadOnly]
        private StrategyPlan currentStrategyPlan;
        private Vector3 originPosition;
        public CardState State { get; private set; } = new();
        public CardData CopySource { get; set; }
        public bool ResistedInvalidation => State.ResistedInvalidation;
        public bool InvalidatedAttack => State.InvalidatedAttack;
        public bool Invalidated => State.Invalidated;
        public bool IsOpened => State.IsOpened;
        public bool IsActiveAttack => State.IsActiveAttack;
        public int ModifiedDamage => State.ModifiedDamage;
        public int StabBuff { get => State.StabBuff; set => State.StabBuff = value; }
        public int DamageBuff { get => State.DamageBuff; set => State.DamageBuff = value; }
        public int DamageDebuff { get => State.DamageDebuff; set => State.DamageDebuff = value; }
        public bool CanInvalidate { get => State.CanInvalidate; set => State.CanInvalidate = value; }
        public bool CanTurn { get => State.CanTurn; set => State.CanTurn = value; }

        public PlanCard NextCard
        {
            get
            {
                int next = DuelManager.StrategyPlanOrder + 1;
                return next < OwnerFieldCtrl.StrategyPlans.Length ? OwnerFieldCtrl.GetCard(next) : null;
            }
        }

        private bool CanDrag => OwnerFieldCtrl is PlayerController player &&
            !player.IsReadyPlanCard && PhaseManager.CurrentPhase == Phase.StrategyPlan;
        public bool Disabled
        {
            get => State.Disabled;
            set
            {
                cardSprite.color = backgroundSprite.color = value ? Color.red : Color.white;
                State.Disabled = value;
            }
        }

        public FieldController OwnerFieldCtrl { get; private set; }
        public CardDeployment CurrentDeployment
        {
            get => State.Deployment;
            set
            {
                State.Deployment = value;
                switch (value)
                {
                    case CardDeployment.Placed:
                        transform.SetPositionAndRotation(originPosition, Quaternion.Euler(0f, 0f, 0f));
                        break;
                    case CardDeployment.Opened:
                        transform.DOLocalMoveZ(0.5f, 0.5f);
                        transform.DOLocalRotate(new Vector3(0f, 0f, 0f), 0.5f);
                        break;
                    case CardDeployment.Turned:
                        transform.DOLocalMoveZ(0.5f, 0.5f);
                        transform.DOLocalRotate(new Vector3(0f, 90f, 180f), 0.5f);
                        break;
                    case CardDeployment.Disabled:
                        transform.DOLocalMoveZ(0.5f, 0.5f);
                        transform.DOLocalRotate(new Vector3(0f, 0f, 180f), 0.5f);
                        break;
                    default:
                        throw new NotImplementedException();
                }
            }
        }
        public StrategyPlan CurrentStrategyPlan
        {
            get => currentStrategyPlan;
            set
            {
                currentStrategyPlan = value;
                originPosition = transform.position;
            }
        }
        public CardData CardData => cardData;

        public void Initialize(CardData cardData, FieldController ownerFieldCtrl)
        {
            transform.DOKill();
            State = new CardState();
            CopySource = null;
            CurrentStrategyPlan = null;
            OwnerFieldCtrl = ownerFieldCtrl;
            Reveal(cardData);
            cardSprite.color = backgroundSprite.color = Color.white;
        }
        public void Initialize(CardData.CardCode cardCode, FieldController ownerFieldCtrl)
        {
            Initialize(Array.Find(AssetDatabase.Instance.CardsData, x => x.ThisCardCode == cardCode), ownerFieldCtrl);
        }

        public void Reveal(CardData data)
        {
            cardData = data;
            if (data != null)
                State.Reveal(data.ThisCardCode, data.Attack, data.GuardPoint, data.Damage);
            cardSprite.sprite = data == null ? null : data.CardSprite;
        }

        public bool CanOpen(PostureType posture)
        {
            return !Disabled && !Invalidated && cardData != null && cardData.CanOpen(posture);
        }

        public void Open()
        {
            if (CurrentDeployment != CardDeployment.Placed || cardData == null || Disabled || Invalidated) return;

            CurrentDeployment = CardDeployment.Opened;
            DuelDisplay.Log($"[{OwnerFieldCtrl.DisplayName}] {DuelDisplay.CardName(this)} 공개");
            PlanCard opponent = OwnerFieldCtrl.OpponentField.CurrentCard;

            // 후공의 카드가 공개된 뒤 선공의 지속 효과와 가드를 먼저 판정한다.
            if (opponent != null && opponent.IsOpened) opponent.Match(this);
            if (Invalidated || Disabled) return;

            cardData.Open(OwnerFieldCtrl);
            if (OwnerFieldCtrl.CurrentCard == this && opponent != null && opponent.IsOpened)
                Match(opponent);
        }

        public void Match(PlanCard opponent)
        {
            if (!IsOpened || opponent.Invalidated || opponent.Disabled) return;

            bool guard = DuelResolver.HasGuardPoint(State, opponent.State);
            int reduction = opponent.DamageDebuff;
            bool resisted = opponent.ResistedInvalidation;
            DuelResolver.Match(State, opponent.State, opponent.OwnerFieldCtrl.PostureCtrl.CurrentPosture);

            if (guard)
                DuelDisplay.Log($"[가드] {DuelDisplay.CardName(this)} 가드 포인트 발동");
            if (opponent.Invalidated)
            {
                DuelDisplay.Log($"[무효] {DuelDisplay.CardName(this)} → {DuelDisplay.CardName(opponent)}");
                if (State.Code == CardData.CardCode.Boudun && opponent.CurrentDeployment == CardDeployment.Turned)
                    opponent.OwnerFieldCtrl.PostureCtrl.UndoPosture();
            }
            if (!resisted && opponent.ResistedInvalidation)
                DuelDisplay.Log($"[저항] {DuelDisplay.CardName(opponent)} 무효화 저항");
            if (opponent.DamageDebuff > reduction && opponent.State.Code != CardData.CardCode.Jonhau)
                DuelDisplay.Log($"[약화] {DuelDisplay.CardName(this)} • 상대 피해 -2");
        }

        public void Turn()
        {
            if (CurrentDeployment != CardDeployment.Placed || Disabled || !CanTurn) return;

            CurrentDeployment = CardDeployment.Turned;
            DuelDisplay.Log($"[{OwnerFieldCtrl.DisplayName}] 카드 꺾기");
            OwnerFieldCtrl.PostureCtrl.SelectTurnPosture();
        }

        public void Disable()
        {
            CurrentDeployment = CardDeployment.Disabled;
            DuelDisplay.Log($"[{OwnerFieldCtrl.DisplayName}] 비활성화된 카드 사용");
            Disabled = true;
        }

        public UniTask ClashStart()
        {
            if (IsOpened || IsActiveAttack) cardData.ClashStart(OwnerFieldCtrl);
            return UniTask.CompletedTask;
        }

        public UniTask CalculateDamage()
        {
            if (IsActiveAttack)
            {
                FieldController opponent = OwnerFieldCtrl.OpponentField;
                cardData.CardType.Execute(this, opponent.CurrentCard, OwnerFieldCtrl, opponent);
            }
            return UniTask.CompletedTask;
        }

        public UniTask Clash()
        {
            if (IsOpened) cardData.Clash(OwnerFieldCtrl);
            return UniTask.CompletedTask;
        }

        public UniTask ClashEnd()
        {
            if (IsOpened) cardData.ClashEnd(OwnerFieldCtrl);
            return UniTask.CompletedTask;
        }

        private void PickUp()
        {
            cardSprite.color = new(1f, 1f, 1f, 1f);
            originPosition = transform.position;
        }

        private void Move()
        {
            Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out RaycastHit hitInfo, Mathf.Infinity, LayerMask.GetMask("Board"));
            transform.position = hitInfo.point + Vector3.up;
        }

        private void Drop()
        {
            // if Card moves to StrategyPlan
            if (Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out RaycastHit hitInfo, Mathf.Infinity, LayerMask.GetMask("Plan Field")) &&
                hitInfo.transform.TryGetComponent(out StrategyPlan strategyPlan))
            {
                cardSprite.color = new(1f, 1f, 1f, 0.5f);

                // if Card doesn't move out of your StrategyPlan
                if (strategyPlan == CurrentStrategyPlan)
                {
                    transform.position = originPosition;
                    return;
                }
                // if Card moves to other StrategyPlan
                else
                {
                    CurrentStrategyPlan.TradeCard(strategyPlan);
                }
            }
            else
            {
                HandManager.Instance.AddCard(CardData);
                CurrentStrategyPlan.ClearStrategyPlan();
                cardSprite.color = new(1f, 1f, 1f, 1f);
            }
        }

        private void OnMouseDown()
        {
            if (!CanDrag) return;

            PickUp();
        }

        private void OnMouseDrag()
        {
            if (!CanDrag) return;

            Move();
        }

        private void OnMouseUp()
        {
            if (!CanDrag) return;

            Drop();
        }
    }

    public enum CardDeployment
    {
        Placed,
        Opened,
        Turned,
        Disabled,
    }
}
