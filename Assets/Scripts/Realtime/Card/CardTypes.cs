using Card.Posture;
using Room;

namespace Card.Types
{
    // 효과 객체는 카드 종류별로 공유한다. 합마다 달라지는 상태는 PlanCard에 둔다.
    public abstract class CardAction : ICardAction
    {
        public void Invalidate(PlanCard targetCard)
        {
            targetCard.Invalidated = true;
        }

        public void Disable(PlanCard targetCard)
        {
            targetCard.Disabled = true;
        }

        public bool IsPostureValid(PlanCard ownerCard)
        {
            return ownerCard.CardData.CanOpen(ownerCard.OwnerFieldCtrl.PostureCtrl.CurrentPosture);
        }

        public bool CheckGuardPoint(PlanCard guardCard, PlanCard opponentCard)
        {
            return guardCard.IsOpened && opponentCard.IsActiveAttack &&
                opponentCard.CardData.Attack != CardData.AttackType.None &&
                guardCard.CardData.GuardPoint.HasFlag(opponentCard.CardData.Attack);
        }

        public virtual void Open(FieldController owner, FieldController opponent) { }

        public virtual void Match(PlanCard ownerCard, PlanCard opponentCard)
        {
            if (CheckGuardPoint(ownerCard, opponentCard))
                Invalidate(opponentCard);
        }

        public virtual bool ResistInvalidation(PlanCard card) => false;

        public void Turn(FieldController owner)
        {
            owner.PostureCtrl.SelectTurnPosture();
        }

        public void Disable(FieldController owner)
        {
            Disable(owner.CurrentCard);
        }

        public virtual void ClashStart(FieldController owner, FieldController opponent)
        {
            PlanCard other = opponent.CurrentCard;
            if (other == null) return;

            // 꺾기 및 공격 옥스는 자세 선택을 마친 후 판정한다.
            if (other.CurrentDeployment == CardDeployment.Turned)
            {
                owner.CurrentCard.Match(other);
                return;
            }

            if (other.CurrentDeployment == CardDeployment.Opened &&
                other.CardData.ThisCardCode == owner.CurrentCard.CardData.ThisCardCode)
            {
                Invalidate(owner.CurrentCard);
            }
        }

        public virtual void Execute(PlanCard ownerCard, PlanCard targetCard, FieldController ownerField, FieldController targetField) { }
        public virtual void Clash(FieldController owner, FieldController opponent) { }
        public virtual void ClashEnd(FieldController owner, FieldController opponent) { }
    }

    public abstract class AttackCard : CardAction
    {
        public override void Execute(PlanCard ownerCard, PlanCard targetCard, FieldController ownerField, FieldController targetField)
        {
            if (!ownerCard.IsActiveAttack || DuelManager.Instance.HasGameEnded || DuelManager.Instance.HasLethalDamage) return;

            int damage = CalculateDamage(ownerCard, targetCard);
            if (damage <= 0) return;

            targetField.ApplyDamage(damage);
            if (DuelManager.Instance.HasGameEnded || DuelManager.Instance.HasLethalDamage) return;

            if (targetCard.IsOpened && targetCard.CardData.CardType is Shulschel)
            {
                ownerField.ApplyDamage(Shulschel.reflectingDamage);
                if (DuelManager.Instance.HasGameEnded || DuelManager.Instance.HasLethalDamage) return;
            }

            Disable(targetCard);
            PostureType finishingPosture = ownerCard.CardData.FinishingPosture;
            if (finishingPosture != PostureType.None)
                ownerField.PostureCtrl.SelectPosture(finishingPosture);
        }

        protected virtual int CalculateDamage(PlanCard attackCard, PlanCard guardCard)
        {
            bool isOpponentPflug = guardCard.OwnerFieldCtrl.PostureCtrl.CurrentPosture == PostureType.Pflug;
            return attackCard.ModifiedDamage - (isOpponentPflug ? 1 : 0);
        }
    }

    public abstract class ActionCard : CardAction { }

    /// <summary>
    /// 무효화되는 대신 피해를 2 증가시킨다.
    /// </summary>
    public class Duhbacel : AttackCard
    {
        public const int extraDamage = 2;

        public override bool ResistInvalidation(PlanCard card)
        {
            card.DamageBuff += extraDamage;
            return true;
        }
    }

    /// <summary>
    /// 상대의 꺾기를 막고, 사용 조건을 만족한 이전 구상 카드를 복사한다.
    /// </summary>
    public class Dupliaren : ActionCard
    {
        public override void Open(FieldController owner, FieldController opponent)
        {
            opponent.CurrentCard.CanTurn = false;

            int order = DuelManager.StrategyPlanOrder;
            if (order == 0) return;

            PlanCard original = owner.CurrentCard;
            CardData source = original.CopySource ?? owner.StrategyPlans[order - 1].FirstPlacedPlanCard?.CardData;
            if (source == null || source.CardType is Dupliaren || !source.CanOpen(owner.PostureCtrl.CurrentPosture)) return;

            PlanCard copy = ObjectPool.GetObject("Card Pool").GetComponent<PlanCard>();
            copy.Initialize(source, owner);
            copy.DamageBuff = original.DamageBuff;
            copy.DamageDebuff = original.DamageDebuff;
            copy.StabBuff = original.StabBuff;
            copy.CanInvalidate = original.CanInvalidate;
            owner.PlaceCard(copy.gameObject);
            copy.Open();
        }
    }

    public class Rangote : AttackCard { }

    /// <summary>
    /// 상대의 꺾기를 막고, 무효화에 저항한 경우 피해 계산 후 자세를 선택한다.
    /// </summary>
    public class Velpuren : AttackCard
    {
        public override void Open(FieldController owner, FieldController opponent)
        {
            opponent.CurrentCard.CanTurn = false;
        }

        public override bool ResistInvalidation(PlanCard card) => true;

        public override void Clash(FieldController owner, FieldController opponent)
        {
            if (owner.CurrentCard.ResistedInvalidation)
                owner.PostureCtrl.SelectPosture();
        }
    }

    /// <summary>
    /// 꺾인 카드 또는 행동 카드를 무효화하고 두 플레이어의 자세를 일치시킨다.
    /// </summary>
    public class Boudun : ActionCard
    {
        public override void Match(PlanCard ownerCard, PlanCard opponentCard)
        {
            if (opponentCard.CurrentDeployment == CardDeployment.Turned)
            {
                Invalidate(opponentCard);
                if (opponentCard.Invalidated)
                    opponentCard.OwnerFieldCtrl.PostureCtrl.UndoPosture();
            }
            else if (opponentCard.IsOpened && opponentCard.CardData.CardType is ActionCard)
            {
                Invalidate(opponentCard);
            }
        }

        public override void Clash(FieldController owner, FieldController opponent)
        {
            owner.PostureCtrl.SelectPosture();
        }

        public override void ClashEnd(FieldController owner, FieldController opponent)
        {
            opponent.PostureCtrl.ChangePosture(owner.PostureCtrl.CurrentPosture);
        }
    }

    public class Shaitelhau : AttackCard
    {
        public override void Match(PlanCard ownerCard, PlanCard opponentCard)
        {
            if (opponentCard.IsActiveAttack && opponentCard.CardData.Attack == CardData.AttackType.UpwardCut)
                Invalidate(opponentCard);
            base.Match(ownerCard, opponentCard);
        }
    }

    public class Shilhau : AttackCard { }

    /// <summary>
    /// 이번 합의 피해를 1 반사하고 다음 구상 카드가 찌르기일 때 피해를 2 증가시킨다.
    /// </summary>
    public class Shulschel : ActionCard
    {
        public const int reflectingDamage = 1;

        public override void Open(FieldController owner, FieldController opponent)
        {
            owner.PostureCtrl.ChangePosture(PostureType.Pflug);
            PlanCard next = owner.CurrentCard.NextCard;
            if (next != null) next.StabBuff += 2;
        }
    }

    public class Aufschtraechen : AttackCard
    {
        public override void ClashEnd(FieldController owner, FieldController opponent)
        {
            PlanCard next = owner.CurrentCard.NextCard;
            if (!owner.CurrentCard.InvalidatedAttack && next != null)
                Disable(next);
        }
    }

    public class Jonhau : AttackCard
    {
        protected override int CalculateDamage(PlanCard attackCard, PlanCard guardCard)
        {
            return attackCard.CardData.Damage + attackCard.DamageBuff;
        }
    }

    public class Johnhoot : ActionCard
    {
        public override void Match(PlanCard ownerCard, PlanCard opponentCard)
        {
            if (!opponentCard.IsActiveAttack) return;

            CardData.AttackType attack = opponentCard.CardData.Attack;
            if (attack == CardData.AttackType.UpwardCut || attack == CardData.AttackType.DownwardCut)
                opponentCard.DamageDebuff += 2;
        }

        public override void Clash(FieldController owner, FieldController opponent)
        {
            owner.PostureCtrl.ChangePosture(PostureType.VomTag);

            PlanCard next = owner.CurrentCard.NextCard;
            if (next == null) return;

            next.CanInvalidate = false;
            next.DamageBuff += 1;
        }
    }

    public class Zverkhau : AttackCard
    {
        public override void Match(PlanCard ownerCard, PlanCard opponentCard)
        {
            if (opponentCard.IsActiveAttack && opponentCard.OwnerFieldCtrl.PostureCtrl.CurrentPosture == PostureType.VomTag)
                Invalidate(opponentCard);
            base.Match(ownerCard, opponentCard);
        }
    }

    public class Krumphau : ActionCard
    {
        public override void Match(PlanCard ownerCard, PlanCard opponentCard)
        {
            if (opponentCard.IsActiveAttack && opponentCard.ModifiedDamage <= 2)
                Invalidate(opponentCard);
        }

        public override void Clash(FieldController owner, FieldController opponent)
        {
            PlanCard next = opponent.CurrentCard.NextCard;
            if (owner.CurrentCard.InvalidatedAttack && next != null)
                Disable(next);
        }
    }

    public class Haeng : ActionCard
    {
        public override void Clash(FieldController owner, FieldController opponent)
        {
            if (!owner.CurrentCard.InvalidatedAttack) return;

            opponent.PostureCtrl.ChangePosture(PostureType.Alber);
            DuelManager.SetPlayerActionToken(owner.SelfUserType);
        }
    }

    public class OchsAttack : AttackCard
    {
        public override void ClashStart(FieldController owner, FieldController opponent) { }
    }
}
