using Card;
using Card.Posture;
using NUnit.Framework;
using Room;
using static Card.CardData;

public class DuelResolverTests
{
    private CardState Open(CardCode code, AttackType attack = AttackType.None, int damage = 0,
        AttackType guard = AttackType.None)
    {
        CardState card = new() { Deployment = CardDeployment.Opened };
        card.Reveal(code, attack, guard, damage);
        return card;
    }

    [TestCase(false, true, CardDeployment.Opened, CardDeployment.Turned)]
    [TestCase(true, false, CardDeployment.Turned, CardDeployment.Placed)]
    [TestCase(true, true, CardDeployment.Placed, CardDeployment.Placed)]
    [TestCase(false, false, CardDeployment.Opened, CardDeployment.Disabled)]
    public void InvalidInputsDoNotDiscardUsableCards(bool open, bool turn, CardDeployment input, CardDeployment result)
    {
        Assert.AreEqual(result, DuelResolver.ChooseDeployment(open, turn, input));
    }

    [Test]
    public void GuardAndResistanceResolveWithoutLoadingTheScene()
    {
        var guard = Open(CardCode.Shilhau, AttackType.Stab, 2, AttackType.Stab);
        var attack = Open(CardCode.Duhbacel, AttackType.Stab, 1);
        Assert.IsTrue(DuelResolver.HasGuardPoint(guard, attack));
        DuelResolver.Match(guard, attack, PostureType.Ochs);
        DuelResolver.Match(guard, attack, PostureType.Ochs);
        Assert.IsTrue(attack.ResistedInvalidation);
        Assert.IsFalse(guard.InvalidatedAttack);
        Assert.AreEqual(2, DuelResolver.CalculateDamage(attack, PostureType.Pflug));
    }

    [Test]
    public void GuardCancelsDamageAndDoesNotChangeFutureMatches()
    {
        var guard = Open(CardCode.Haeng, guard: AttackType.DownwardCut);
        var attack = Open(CardCode.Jonhau, AttackType.DownwardCut, 4);
        DuelResolver.Match(guard, attack, PostureType.VomTag);
        Assert.IsTrue(guard.InvalidatedAttack);
        Assert.AreEqual(0, DuelResolver.CalculateDamage(attack, PostureType.Pflug));

        var second = Open(CardCode.Jonhau, AttackType.DownwardCut, 4);
        DuelResolver.Match(Open(CardCode.Johnhoot), second, PostureType.VomTag);
        Assert.AreEqual(4, DuelResolver.CalculateDamage(second, PostureType.Pflug));
    }

    [Test]
    public void NewMatchHasFreshTurnPostureAndHealth()
    {
        DuelState first = new() { TurnCount = 8, StrategyPlanOrder = 2, ActionToken = UserType.Player2 };
        first.Player1.ApplyDamage(14);
        first.Player2.Posture = PostureType.Ochs;
        first.CurrentPhase = Phase.GameOver;

        DuelState next = new();
        Assert.AreEqual(0, first.Player1.Hp);
        Assert.IsTrue(first.HasGameEnded);
        Assert.AreEqual(10, next.Player1.Hp);
        Assert.AreEqual(PostureType.VomTag, next.Player2.Posture);
        Assert.AreEqual(Phase.PreGame, next.CurrentPhase);
        Assert.AreEqual(1, next.TurnCount);
        Assert.AreEqual(0, next.StrategyPlanOrder);
        Assert.AreEqual(UserType.None, next.ActionToken);
    }
}
