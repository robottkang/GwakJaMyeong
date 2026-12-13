using Card.Posture;
using Room;
using Room.UI;

namespace Card.Types
{
    // 효과 객체는 카드 종류별로 공유한다. 합마다 달라지는 상태는 PlanCard에 둔다.
    public abstract class CardAction : ICardAction
    {
        public virtual void Open(FieldController owner, FieldController opponent) { }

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
                DuelResolver.Invalidate(owner.CurrentCard.State);
                string result = owner.CurrentCard.Invalidated ? "무효" : "저항";
                DuelDisplay.Log($"[{owner.DisplayName}] 같은 카드 • {DuelDisplay.CardName(owner.CurrentCard)} {result}");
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

            int damage = DuelResolver.CalculateDamage(ownerCard.State, targetField.PostureCtrl.CurrentPosture);
            string name = ownerCard.State.Code == CardData.CardCode.OchsAttack ? "공격 옥스" : DuelDisplay.CardName(ownerCard);
            DuelDisplay.Log($"[{ownerField.DisplayName}] {name} 피해 {ownerCard.CardData.Damage} → {damage}");
            if (damage <= 0) return;

            targetField.ApplyDamage(damage);
            if (DuelManager.Instance.HasGameEnded || DuelManager.Instance.HasLethalDamage) return;

            int reflectedDamage = DuelResolver.ReflectedDamage(targetCard.State, damage);
            if (reflectedDamage > 0)
            {
                DuelDisplay.Log($"[반사] {DuelDisplay.CardName(targetCard)} 피해 {reflectedDamage}");
                ownerField.ApplyDamage(reflectedDamage);
                if (DuelManager.Instance.HasGameEnded || DuelManager.Instance.HasLethalDamage) return;
            }

            targetCard.Disabled = true;
            DuelDisplay.Log($"[{targetField.DisplayName}] 피해로 이번 카드 비활성화");
            PostureType finishingPosture = ownerCard.CardData.FinishingPosture;
            if (finishingPosture != PostureType.None)
                ownerField.PostureCtrl.SelectPosture(finishingPosture);
        }
    }

    public abstract class ActionCard : CardAction { }

    /// <summary>
    /// 무효화되는 대신 피해를 2 증가시킨다.
    /// </summary>
    public class Duhbacel : AttackCard { }

    /// <summary>
    /// 상대의 꺾기를 막고, 사용 조건을 만족한 이전 구상 카드를 복사한다.
    /// </summary>
    public class Dupliaren : ActionCard
    {
        public override void Open(FieldController owner, FieldController opponent)
        {
            opponent.CurrentCard.CanTurn = false;
            DuelDisplay.Log($"[{opponent.DisplayName}] 이번 합 꺾기 금지");

            int order = DuelManager.StrategyPlanOrder;
            if (order == 0) return;

            PlanCard original = owner.CurrentCard;
            CardData source = original.CopySource ?? owner.StrategyPlans[order - 1].FirstPlacedPlanCard?.CardData;
            if (source == null || !DuelResolver.CanCopy(source.ThisCardCode, source.CanOpen(owner.PostureCtrl.CurrentPosture)))
            {
                DuelDisplay.Log($"[{owner.DisplayName}] 복사할 수 있는 이전 카드 없음");
                return;
            }

            PlanCard copy = ObjectPool.GetObject("Card Pool").GetComponent<PlanCard>();
            copy.Initialize(source, owner);
            copy.State.CopyModifiers(original.State);
            DuelDisplay.Log($"[{owner.DisplayName}] 이전 구상 카드 복사");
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
            DuelDisplay.Log($"[{opponent.DisplayName}] 이번 합 꺾기 금지");
        }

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
        public override void Clash(FieldController owner, FieldController opponent)
        {
            owner.PostureCtrl.SelectPosture();
        }

        public override void ClashEnd(FieldController owner, FieldController opponent)
        {
            opponent.PostureCtrl.ChangePosture(owner.PostureCtrl.CurrentPosture);
        }
    }

    public class Shaitelhau : AttackCard { }

    public class Shilhau : AttackCard { }

    /// <summary>
    /// 이번 합의 피해를 1 반사하고 다음 구상 카드가 찌르기일 때 피해를 2 증가시킨다.
    /// </summary>
    public class Shulschel : ActionCard
    {
        public override void Open(FieldController owner, FieldController opponent)
        {
            owner.PostureCtrl.ChangePosture(PostureType.Pflug);
            PlanCard next = owner.CurrentCard.NextCard;
            if (next == null) return;
            next.StabBuff += 2;
            DuelDisplay.Log($"[{owner.DisplayName}] 다음 찌르기 피해 +2");
        }
    }

    public class Aufschtraechen : AttackCard
    {
        public override void ClashEnd(FieldController owner, FieldController opponent)
        {
            PlanCard next = owner.CurrentCard.NextCard;
            if (!owner.CurrentCard.InvalidatedAttack && next != null)
            {
                next.Disabled = true;
                DuelDisplay.Log($"[{next.OwnerFieldCtrl.DisplayName}] 다음 구상 카드 비활성화");
            }
        }
    }

    public class Jonhau : AttackCard { }

    public class Johnhoot : ActionCard
    {
        public override void Clash(FieldController owner, FieldController opponent)
        {
            owner.PostureCtrl.ChangePosture(PostureType.VomTag);

            PlanCard next = owner.CurrentCard.NextCard;
            if (next == null) return;

            next.CanInvalidate = false;
            next.DamageBuff += 1;
            DuelDisplay.Log($"[{owner.DisplayName}] 다음 카드 무효화 방지, 피해 +1");
        }
    }

    public class Zverkhau : AttackCard { }

    public class Krumphau : ActionCard
    {
        public override void Clash(FieldController owner, FieldController opponent)
        {
            PlanCard next = opponent.CurrentCard.NextCard;
            if (owner.CurrentCard.InvalidatedAttack && next != null)
            {
                next.Disabled = true;
                DuelDisplay.Log($"[{next.OwnerFieldCtrl.DisplayName}] 다음 구상 카드 비활성화");
            }
        }
    }

    public class Haeng : ActionCard
    {
        public override void Clash(FieldController owner, FieldController opponent)
        {
            if (!owner.CurrentCard.InvalidatedAttack) return;

            opponent.PostureCtrl.ChangePosture(PostureType.Alber);
            DuelManager.SetPlayerActionToken(owner.SelfUserType);
            DuelDisplay.Log($"[{owner.DisplayName}] 다음 합 선공");
        }
    }

    public class OchsAttack : AttackCard
    {
        public override void ClashStart(FieldController owner, FieldController opponent) { }
    }
}
