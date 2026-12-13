using Card;
using Card.Posture;
using NUnit.Framework;
using Room;
using Room.UI;

public class StrategyPreviewTests
{
    private CardData LoadCard(string name)
    {
        CardData card = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>($"Assets/ScriptableObjects/CardData/{name}.asset");
        Assert.IsNotNull(card, name);
        return card;
    }

    [Test]
    public void ReorderingActionsChangesWhichAttackCanOpen()
    {
        CardData attack = LoadCard("존하우");
        StrategyPreview first = new(LoadCard("존훗"), PostureType.Alber);
        StrategyPreview second = new(attack, first.Ending);
        Assert.AreEqual(PostureType.VomTag, second.Opening);
        Assert.AreEqual(PostureType.Alber, second.Ending);

        StrategyPreview swapped = new(attack, PostureType.Alber);
        Assert.IsFalse(swapped.CanOpen);
        Assert.AreEqual(StrategyPreview.All, swapped.Ending);
    }

    [Test]
    public void OnlyTheMatchingBranchContinuesWhenSeveralPosturesArePossible()
    {
        StrategyPreview first = new(LoadCard("쉴하우"), PostureType.VomTag);
        Assert.AreEqual(PostureType.Ochs | PostureType.Pflug, first.Ending);

        StrategyPreview second = new(LoadCard("즈버크하우"), first.Ending);
        Assert.AreEqual(PostureType.Ochs, second.Opening);
        Assert.AreEqual(PostureType.Ochs, second.Ending);
    }

    [Test]
    public void PflugCannotBeChosenTwiceInARow()
    {
        StrategyPreview first = new(LoadCard("슐뤼셀"), PostureType.VomTag);
        Assert.AreEqual(PostureType.Pflug, first.Ending);
        Assert.AreEqual(PostureType.Ochs, new StrategyPreview(LoadCard("랑오트"), first.Ending).Ending);
        PostureType choices = StrategyPreview.All & ~PostureType.Pflug;
        Assert.AreEqual(choices, new StrategyPreview(LoadCard("뷘든"), first.Ending).Ending);
        Assert.AreEqual(choices, new StrategyPreview(LoadCard("존하우"), first.Ending).Ending);
    }

    [Test]
    public void DupliarenOnlyCopiesTheOriginalCardInValidPostures()
    {
        CardData copy = LoadCard("듀플리에렌");
        StrategyPreview partial = new(copy, PostureType.VomTag | PostureType.Ochs, LoadCard("존하우"));
        Assert.AreEqual(PostureType.VomTag, partial.CopyPostures);
        Assert.AreEqual(PostureType.Alber | PostureType.Ochs, partial.Ending);

        StrategyPreview repeated = new(copy, PostureType.Pflug, copy);
        Assert.AreEqual(PostureType.None, repeated.CopyPostures);
        Assert.AreEqual(PostureType.Pflug, repeated.Ending);
        Assert.AreEqual(PostureType.None, new StrategyPreview(copy, PostureType.Alber).CopyPostures);
    }

    [TestCase(CardDeployment.Placed, false)]
    [TestCase(CardDeployment.Turned, false)]
    [TestCase(CardDeployment.Disabled, false)]
    [TestCase(CardDeployment.Opened, true)]
    public void OnlyRevealedCardsCanBeNamedInPublicHistory(CardDeployment deployment, bool visible)
    {
        CardState state = new() { Deployment = deployment };
        Assert.IsFalse(DuelDisplay.IsPublicCard(state));
        state.Reveal(CardData.CardCode.Jonhau, CardData.AttackType.DownwardCut, CardData.AttackType.None, 4);
        Assert.AreEqual(visible, DuelDisplay.IsPublicCard(state));

        state.Reveal(CardData.CardCode.OchsAttack, CardData.AttackType.None, CardData.AttackType.None, 2);
        Assert.IsFalse(DuelDisplay.IsPublicCard(state));
    }

    [Test]
    public void EmptySlotDoesNotMakeLaterCardsUnconditionallyAvailable()
    {
        StrategyPreview empty = new(null, PostureType.VomTag);
        Assert.IsFalse(empty.CanOpen);
        StrategyPreview next = new(LoadCard("존하우"), empty.Ending);
        Assert.AreEqual(PostureType.VomTag, next.Opening);
        Assert.AreNotEqual(empty.Ending, next.Opening);
    }
}
