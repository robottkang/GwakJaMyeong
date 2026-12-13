using Card;
using Card.Posture;
using static Card.CardData;

namespace Room
{
    public class DuelState
    {
        public int TurnCount { get; set; } = 1;
        public int StrategyPlanOrder { get; set; }
        public UserType ActionToken { get; set; }
        public Phase CurrentPhase { get; set; } = Phase.PreGame;
        public bool IsInDuel { get; set; }
        public bool HasGameEnded => CurrentPhase == Phase.GameOver;

        public FieldState Player1 { get; } = new();
        public FieldState Player2 { get; } = new();

        public FieldState GetField(UserType user)
        {
            return user == UserType.Player1 ? Player1 : Player2;
        }
    }

    public class FieldState
    {
        public int Hp { get; private set; } = 10;
        public PostureType Posture { get; set; } = PostureType.VomTag;

        public void ApplyDamage(int damage)
        {
            if (damage > 0) Hp = System.Math.Max(0, Hp - damage);
        }
    }

    public class CardState
    {
        public CardCode? Code { get; private set; }
        public AttackType Attack { get; private set; }
        public AttackType GuardPoint { get; private set; }
        public int Damage { get; private set; }
        public CardDeployment Deployment { get; set; }
        public bool CanTurn { get; set; } = true;
        public bool CanInvalidate { get; set; } = true;
        public bool Invalidated { get; set; }
        public bool Disabled { get; set; }
        public bool ResistedInvalidation { get; set; }
        public bool InvalidatedAttack { get; set; }
        public int DamageBuff { get; set; }
        public int DamageDebuff { get; set; }
        public int StabBuff { get; set; }
        public bool IsOpened => Deployment == CardDeployment.Opened && Code.HasValue && !Disabled && !Invalidated;
        public bool IsActiveAttack => (IsOpened && Attack != AttackType.None) ||
            (Deployment == CardDeployment.Turned && Code == CardCode.OchsAttack && !Disabled && !Invalidated);
        public int ModifiedDamage => Damage + DamageBuff + (Attack == AttackType.Stab ? StabBuff : 0) -
            (Code == CardCode.Jonhau ? 0 : DamageDebuff);

        // 공개 전에도 다음 구상 카드에 적용된 효과는 유지한다.
        public void Reveal(CardCode code, AttackType attack, AttackType guardPoint, int damage)
        {
            Code = code;
            Attack = attack;
            GuardPoint = guardPoint;
            Damage = damage;
        }

        public void CopyModifiers(CardState original)
        {
            DamageBuff = original.DamageBuff;
            DamageDebuff = original.DamageDebuff;
            StabBuff = original.StabBuff;
            CanInvalidate = original.CanInvalidate;
        }
    }
}
