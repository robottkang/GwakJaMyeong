using Card;
using Card.Posture;
using static Card.CardData;

namespace Room
{
    public static class DuelResolver
    {
        public static bool CanOpen(bool isAttack, PostureType required, PostureType posture)
        {
            return !isAttack || (posture != PostureType.None && required.HasFlag(posture));
        }

        public static bool CanCopy(CardCode code, bool canOpen)
        {
            return code != CardCode.Dupliaren && canOpen;
        }

        public static PostureType AvailablePostures(PostureType current, PostureType choices)
        {
            choices &= PostureType.VomTag | PostureType.Pflug | PostureType.Ochs | PostureType.Alber;
            if (current == PostureType.Pflug) choices &= ~PostureType.Pflug;
            return choices;
        }

        public static CardDeployment ChooseDeployment(bool canOpen, bool canTurn, CardDeployment choice)
        {
            if (!canOpen && !canTurn) return CardDeployment.Disabled;
            if (choice != CardDeployment.Opened && choice != CardDeployment.Turned) return CardDeployment.Placed;
            if (!canOpen) return CardDeployment.Turned;
            if (choice == CardDeployment.Opened || choice == CardDeployment.Turned && canTurn)
                return choice;

            return CardDeployment.Placed;
        }

        public static bool HasGuardPoint(CardState owner, CardState other)
        {
            return owner.IsOpened && other.IsActiveAttack && other.Attack != AttackType.None &&
                owner.GuardPoint.HasFlag(other.Attack);
        }

        public static void Invalidate(CardState target)
        {
            if (!target.CanInvalidate || target.Disabled || target.Invalidated || target.ResistedInvalidation) return;
            if (target.IsOpened && (target.Code == CardCode.Duhbacel || target.Code == CardCode.Velpuren))
            {
                target.ResistedInvalidation = true;
                if (target.Code == CardCode.Duhbacel) target.DamageBuff += 2;
                return;
            }

            target.Invalidated = true;
        }

        public static void Match(CardState owner, CardState other, PostureType otherPosture)
        {
            if (!owner.IsOpened || other.Disabled || other.Invalidated) return;

            bool isAttack = other.IsActiveAttack;
            bool invalidate = HasGuardPoint(owner, other);
            switch (owner.Code)
            {
                case CardCode.Boudun:
                    invalidate |= other.Deployment == CardDeployment.Turned || other.IsOpened && !isAttack;
                    break;
                case CardCode.Shaitelhau:
                    invalidate |= isAttack && other.Attack == AttackType.UpwardCut;
                    break;
                case CardCode.Johnhoot:
                    if (isAttack && (other.Attack == AttackType.UpwardCut || other.Attack == AttackType.DownwardCut))
                        other.DamageDebuff += 2;
                    break;
                case CardCode.Zverkhau:
                    invalidate |= isAttack && otherPosture == PostureType.VomTag;
                    break;
                case CardCode.Krumphau:
                    invalidate |= isAttack && other.ModifiedDamage <= 2;
                    break;
            }

            if (!invalidate) return;
            Invalidate(other);
            if (isAttack && other.Invalidated) owner.InvalidatedAttack = true;
        }

        public static int CalculateDamage(CardState attack, PostureType target)
        {
            if (!attack.IsActiveAttack) return 0;

            int damage = attack.ModifiedDamage;
            if (target == PostureType.Pflug && attack.Code != CardCode.Jonhau) damage--;
            return System.Math.Max(0, damage);
        }

        public static int ReflectedDamage(CardState target, int damage)
        {
            return damage > 0 && target.IsOpened && target.Code == CardCode.Shulschel ? 1 : 0;
        }
    }
}
