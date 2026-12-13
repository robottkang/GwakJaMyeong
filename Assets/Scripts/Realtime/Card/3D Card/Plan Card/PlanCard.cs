using Card.Posture;
using Card.Types;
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
        private CardDeployment currentDeployment;
        [SerializeField, ReadOnly]
        private StrategyPlan currentStrategyPlan;
        private Vector3 originPosition;
        private bool invalidated = false;
        private bool disabled = false;
        public CardData CopySource { get; set; }
        public bool ResistedInvalidation { get; private set; }
        public bool InvalidatedAttack { get; private set; }
        public int StabBuff { get; set; }
        public bool IsOpened => CurrentDeployment == CardDeployment.Opened && !Disabled && !Invalidated;
        public bool IsActiveAttack => IsOpened && cardData.CardType is AttackCard ||
            CurrentDeployment == CardDeployment.Turned && cardData != null && cardData.CardType is OchsAttack &&
            !Disabled && !Invalidated;
        public int ModifiedDamage => cardData.Damage + DamageBuff - DamageDebuff +
            (cardData.Attack == CardData.AttackType.Stab ? StabBuff : 0);
        public PlanCard NextCard
        {
            get
            {
                int next = DuelManager.StrategyPlanOrder + 1;
                return next < OwnerFieldCtrl.StrategyPlans.Length ? OwnerFieldCtrl.GetCard(next) : null;
            }
        }

        public bool CanMove { get; set; } = false;
        private bool CanDrag => CanMove && OwnerFieldCtrl is PlayerController &&
            !PlayerController.Instance.IsReadyPlanCard && PhaseManager.CurrentPhase == Phase.StrategyPlan;
        public int DamageBuff { get; set; } = 0;
        public int DamageDebuff { get; set; } = 0;
        /// <summary>
        /// 무효화 가능 여부
        /// </summary>
        public bool CanInvalidate { get; set; } = true;
        /// <summary>
        /// 무효화 여부
        /// </summary>
        public bool Invalidated
        {
            get => invalidated;
            set
            {
                if (!value)
                {
                    invalidated = false;
                    return;
                }
                if (!CanInvalidate || Disabled || invalidated || ResistedInvalidation) return;

                if (IsOpened && cardData.CardType.ResistInvalidation(this))
                    ResistedInvalidation = true;
                else
                    invalidated = true;
            }
        }
        /// <summary>
        /// 비활성화 여부
        /// </summary>
        public bool Disabled
        {
            get => disabled;
            set
            {
                cardSprite.color = backgroundSprite.color = value ? Color.red : Color.white;
                disabled = value;
            }
        }
        /// <summary>
        /// 꺾기 가능 여부
        /// </summary>
        public bool CanTurn { get; set; } = true;

        public FieldController OwnerFieldCtrl { get; private set; }
        public CardDeployment CurrentDeployment
        {
            get => currentDeployment;
            set
            {
                currentDeployment = value;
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

        private void Awake()
        {
            PhaseEventBus.Subscribe(Phase.StrategyPlan, () => CanMove = true);
            PhaseEventBus.Subscribe(Phase.Duel, () => CanMove = false);
        }

        public void Initialize(CardData cardData, FieldController ownerFieldCtrl)
        {
            transform.DOKill();
            CopySource = null;
            ResistedInvalidation = false;
            InvalidatedAttack = false;
            StabBuff = 0;
            DamageBuff = 0;
            DamageDebuff = 0;
            CanInvalidate = true;
            Invalidated = false;
            disabled = false;
            CanTurn = true;
            currentDeployment = CardDeployment.Placed;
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

            bool isAttack = opponent.IsActiveAttack;
            cardData.CardType.Match(this, opponent);
            if (isAttack && opponent.Invalidated) InvalidatedAttack = true;
        }

        public void Turn()
        {
            if (CurrentDeployment != CardDeployment.Placed || Disabled || !CanTurn) return;

            CurrentDeployment = CardDeployment.Turned;
            OwnerFieldCtrl.PostureCtrl.SelectTurnPosture();
        }

        public void Disable()
        {
            CurrentDeployment = CardDeployment.Disabled;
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

    public enum CardActionType
    {
        Open,
        Turn,
        ClashStart,
        Clash,
        ClashEnd,
    }
}
