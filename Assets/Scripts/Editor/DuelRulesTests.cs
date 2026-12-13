using Card;
using NUnit.Framework;
using Swordcraft;
using System.IO;
using System.Linq;
using UnityEngine;
using AssetsDB = UnityEditor.AssetDatabase;

public class DuelRulesTests
{
    [System.Serializable]
    private class Catalog { public CardDefinition[] cards = null; }

    public static CardDefinition[] Definitions()
    {
        return AssetsDB.FindAssets("t:CardData", new[] { "Assets/ScriptableObjects/CardData" })
            .Select(guid => AssetsDB.LoadAssetAtPath<CardData>(AssetsDB.GUIDToAssetPath(guid)).Definition).ToArray();
    }

    [Test]
    public void ClientAndServerUseTheSameRules()
    {
        CardDefinition[] server = JsonUtility.FromJson<Catalog>(File.ReadAllText("Shared/cards.json")).cards;
        var all = Definitions();
        Assert.AreEqual(15, all.Length);
        CollectionAssert.AreEquivalent(all.Select(x => JsonUtility.ToJson(x)), server.Select(x => JsonUtility.ToJson(x)));
    }

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(2, 0)]
    [TestCase(0, 1)]
    [TestCase(1, 2)]
    public void TwoBotsCompleteAMatchWithinTheRules(int first, int second)
    {
        var cards = Definitions();
        var agents = new[] { new BotPlayerAgent(cards, first, 7), new BotPlayerAgent(cards, second, 8) };
        var game = new DuelEngine(cards, DeckValidator.StarterDeck, DeckValidator.StarterDeck, 52);
        for (int i = 0; i < 1500; i++)
        {
            var view = game.View(1);
            if (view.phase == "GameOver")
            {
                Assert.That(view.winner, Is.InRange(1, 2));
                Assert.IsTrue(view.self.hp == 0 || view.opponent.hp == 0);
                return;
            }

            if (string.IsNullOrEmpty(view.request)) view = game.View(2);
            var move = agents[view.seat - 1].Choose(view);
            Assert.NotNull(move);
            Assert.IsTrue(game.TryApply(view.seat, move));
            Assert.IsFalse(game.TryApply(view.seat, move));
        }
        Assert.Fail("Duel did not terminate.");
    }

    [Test]
    public void AbortingOneSessionDoesNotClearAnotherSessionsStateOrPendingInput()
    {
        var cards = Definitions();
        var deck = DeckValidator.StarterDeck;
        DuelEngine a = new(cards, deck, deck, 8);
        DuelEngine b = new(cards, deck, deck, 8);
        var before = b.View(b.View(1).first);
        a.Abort();
        Assert.AreEqual("GameOver", a.View(1).phase);
        Assert.AreEqual(JsonUtility.ToJson(before), JsonUtility.ToJson(b.View(before.seat)));
        Assert.IsTrue(b.TryApply(before.seat, new BotPlayerAgent(cards, 0, 0).Choose(before)));
    }
}
