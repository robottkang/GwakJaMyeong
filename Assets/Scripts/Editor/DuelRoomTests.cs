using System.Collections;
using Card;
using NUnit.Framework;
using Room;
using Room.UI;
using Strategium;
using Swordcraft;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class DuelRoomTests
{
    [UnityTearDown]
    public IEnumerator CloseRoom()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator BotGameUsesTheSelectedDeckAndRestoresItOnReturn()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        Assert.IsTrue(Object.FindObjectOfType<Inventory>().TryLoad(DeckRules.StarterDeck));
        GameObject.Find("Training Button").GetComponent<Button>().onClick.Invoke();
        yield return null;
        GameObject.Find("Normal Button").GetComponent<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Assert.AreEqual("Room", SceneManager.GetActiveScene().name);
        var connection = Object.FindObjectOfType<GameConnection>();
        Assert.IsFalse(connection.Online);
        Assert.AreEqual(1, connection.Difficulty);
        Object.FindObjectOfType<ReadyButton>().Ready();
        DuelManager duel = Object.FindObjectOfType<DuelManager>();
        PlayerController player = Object.FindObjectOfType<PlayerController>();
        Assert.AreEqual(5, duel.State.hand.Length);
        float until = Time.realtimeSinceStartup + 15f;
        while (duel.State.turn == 1 && duel.State.winner == 0 && Time.realtimeSinceStartup < until)
        {
            DuelSnapshot s = duel.State;
            switch (s.request)
            {
                case "Posture":
                    player.PostureCtrl.Choose((Card.Posture.PostureType)(s.postures & -s.postures));
                    break;
                case "Plan":
                    Assert.IsTrue(player.Place(0, player.StrategyPlans[0]));
                    Assert.IsFalse(player.Place(0, player.StrategyPlans[1]));
                    Assert.IsTrue(player.Place(1, player.StrategyPlans[1]));
                    Assert.IsTrue(player.Place(2, player.StrategyPlans[2]));
                    player.Move(player.StrategyPlans[1], player.StrategyPlans[2]);
                    Assert.AreEqual(2, Object.FindObjectsOfType<RoomCard>().Length);
                    Assert.IsTrue(player.Confirm());
                    break;
                case "Deploy":
                    Object.FindObjectOfType<PlanCardController>().Choose(true);
                    break;
            }
            yield return null;
        }
        Assert.IsTrue(duel.State.turn > 1 || duel.State.winner != 0);
        Object.FindObjectOfType<RoomManager>().LeaveRoom();
        yield return null;
        yield return null;
        yield return null;
        Assert.AreEqual("Strategium", SceneManager.GetActiveScene().name);
        CollectionAssert.AreEquivalent(DeckRules.StarterDeck, Object.FindObjectOfType<Inventory>().Codes);
    }
}
