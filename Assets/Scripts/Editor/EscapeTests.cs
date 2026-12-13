using System.Collections;
using System.Collections.Generic;
using Card;
using NUnit.Framework;
using Room;
using Room.UI;
using Strategium;
using Swordcraft;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class EscapeTests
{
    [UnityTearDown]
    public IEnumerator CloseGame()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    private static Transform FirstHit(Transform target)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)target;
        EventSystem events = EventSystem.current;
        PointerEventData pointer = new(events) { position = rect.TransformPoint(rect.rect.center) };
        List<RaycastResult> hits = new();
        events.RaycastAll(pointer, hits);
        Assert.IsNotEmpty(hits);
        return hits[0].gameObject.transform;
    }

    [UnityTest]
    public IEnumerator EscapeDismissesDeckOverlaysBeforeOfferingToQuit()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        var game = Object.FindObjectOfType<GameManager>();
        var display = Object.FindObjectOfType<DisplayManager>();
        var deck = Object.FindObjectOfType<DeckManager>();
        var card = Object.FindObjectOfType<DeckBuildingCard>().gameObject;
        var training = GameObject.Find("Training Button").GetComponent<Button>();
        Assert.IsTrue(display.TryDisplay(card));
        yield return null;
        Assert.IsTrue(FirstHit(training.transform).IsChildOf(display.transform));
        game.HandleEscape();
        Assert.IsFalse(display.IsDisplaying);
        Assert.IsFalse(game.IsConfirming);

        Assert.IsTrue(Object.FindObjectOfType<Inventory>().TryLoad(DeckRules.StarterDeck));
        training.onClick.Invoke();
        Assert.IsTrue(deck.IsUsingEscape);
        Assert.IsNotNull(GameObject.Find("Training Panel"));
        Assert.IsFalse(display.TryDisplay(card));
        game.HandleEscape();
        Assert.IsFalse(deck.IsUsingEscape);
        Assert.IsNull(GameObject.Find("Training Panel"));
        Assert.IsFalse(game.IsConfirming);

        GameObject.Find("Clear Deck Button").GetComponent<Button>().onClick.Invoke();
        Assert.IsTrue(deck.IsUsingEscape);
        game.HandleEscape();
        Assert.IsFalse(deck.IsUsingEscape);
        Assert.IsFalse(game.IsConfirming);
        Assert.AreEqual(11, Object.FindObjectOfType<Inventory>().Content.Length);

        game.HandleEscape();
        Assert.IsTrue(game.IsConfirming);
        Assert.IsFalse(display.TryDisplay(card));
        yield return null;
        Assert.IsTrue(FirstHit(training.transform).IsChildOf(GameObject.Find("Exit Confirmation").transform));
        game.HandleEscape();
        Assert.IsFalse(game.IsConfirming);
        Assert.AreEqual("Strategium", SceneManager.GetActiveScene().name);
    }

    [UnityTest]
    public IEnumerator BotDuelRequiresConfirmationAfterClosingCardInfo()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        Assert.IsTrue(Object.FindObjectOfType<Inventory>().TryLoad(DeckRules.StarterDeck));
        GameObject.Find("Training Button").GetComponent<Button>().onClick.Invoke();
        GameObject.Find("Normal Button").GetComponent<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Object.FindObjectOfType<ReadyButton>().Ready();
        var game = Object.FindObjectOfType<GameManager>();
        var display = Object.FindObjectOfType<DisplayManager>();
        Assert.IsTrue(display.TryDisplay(Object.FindObjectOfType<RoomCard>().gameObject));
        game.HandleEscape();
        Assert.IsFalse(display.IsDisplaying);
        Assert.IsFalse(game.IsConfirming);
        Assert.AreEqual("Room", SceneManager.GetActiveScene().name);

        game.HandleEscape();
        Assert.IsTrue(game.IsConfirming);
        game.HandleEscape();
        yield return null;
        Assert.IsFalse(game.IsConfirming);
        Assert.AreEqual("Room", SceneManager.GetActiveScene().name);
        Object.FindObjectOfType<RoomManager>().RequestLeave();
        Assert.IsTrue(game.IsConfirming);
        GameObject.Find("Exit Confirmation/Shade/Dialog/Accept Button").GetComponent<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Assert.AreEqual("Strategium", SceneManager.GetActiveScene().name);
        Assert.IsFalse(game.IsConfirming);
    }

    [UnityTest]
    public IEnumerator LobbyEscapeDismissesTextEntryThenReturnsToDeck()
    {
        yield return new EnterPlayMode();
        if (System.Environment.GetEnvironmentVariable("GWAK_TEST_SERVER") != "1")
            Assert.Ignore("Set GWAK_TEST_SERVER=1 for the lobby input test.");

        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        Assert.IsTrue(Object.FindObjectOfType<Inventory>().TryLoad(DeckRules.StarterDeck));
        Object.FindObjectOfType<ServerConnector>().JoinLobby();
        float until = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().name != "Lobby" && Time.realtimeSinceStartup < until)
            yield return null;

        Assert.AreEqual("Lobby", SceneManager.GetActiveScene().name);
        yield return null;
        var game = Object.FindObjectOfType<GameManager>();
        var input = GameObject.Find("InputField (TMP)").GetComponent<TMP_InputField>();
        EventSystem.current.SetSelectedGameObject(input.gameObject);
        input.ActivateInputField();
        yield return null;
        Assert.AreEqual(input.gameObject, EventSystem.current.currentSelectedGameObject);
        game.HandleEscape();
        Assert.IsNull(EventSystem.current.currentSelectedGameObject);
        Assert.IsFalse(game.IsConfirming);
        Assert.AreEqual("Lobby", SceneManager.GetActiveScene().name);
        game.HandleEscape();
        yield return null;
        yield return null;
        Assert.AreEqual("Strategium", SceneManager.GetActiveScene().name);
        Assert.IsFalse(Object.FindObjectOfType<GameConnection>().Online);
    }
}
