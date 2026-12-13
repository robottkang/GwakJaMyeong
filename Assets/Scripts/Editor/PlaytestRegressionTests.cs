using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Card;
using NUnit.Framework;
using Room;
using Room.UI;
using Strategium;
using Swordcraft;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class PlaytestRegressionTests
{
    [UnityTearDown]
    public IEnumerator CloseGame()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    private IEnumerator Begin()
    {
        var load = SceneManager.LoadSceneAsync("Strategium");
        while (!load.isDone) yield return null;
        yield return null;
        Assert.IsTrue(Object.FindObjectOfType<Inventory>().TryLoad(DeckRules.StarterDeck));
        GameObject.Find("Training Button").GetComponent<Button>().onClick.Invoke();
        yield return null;
        GameObject.Find("Hard Button").GetComponent<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Assert.AreEqual("Room", SceneManager.GetActiveScene().name);
        Assert.AreEqual(2, Object.FindObjectOfType<GameConnection>().Difficulty);
        Object.FindObjectOfType<ReadyButton>().Ready();
        var duel = Object.FindObjectOfType<DuelManager>();
        float timeout = Time.realtimeSinceStartup + 10f;
        while (duel.State.request != "Posture" && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.AreEqual("Posture", duel.State.request);
        yield return null;
    }

    private static List<RaycastResult> UIHits(Vector2 position)
    {
        var es = EventSystem.current;
        var hits = new List<RaycastResult>();
        es.RaycastAll(new PointerEventData(es) { position = position }, hits);
        return hits;
    }

    [UnityTest]
    public IEnumerator DeckLibraryButtonReceivesInput()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        var button = GameObject.Find("Deck Management Button").GetComponent<Button>();
        Assert.IsTrue(button.IsInteractable(), "Deck management is disabled at entry.");
        Canvas.ForceUpdateCanvases();
        Assert.Greater(button.transform.position.x, GameObject.Find("Import Code Button").transform.position.x);
        var rect = (RectTransform)button.transform;
        var hit = UIHits(rect.TransformPoint(rect.rect.center)).FirstOrDefault().gameObject;
        Assert.AreEqual(button, hit?.GetComponentInParent<Button>());
        button.onClick.Invoke();
        yield return null;
        Assert.IsFalse(GameObject.Find("Save Deck Button").GetComponent<Button>().IsInteractable());
    }

    [UnityTest]
    public IEnumerator TrainingAndLobbyRequireACompleteDeck()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        var training = GameObject.Find("Training Button").GetComponent<Button>();
        var enter = GameObject.Find("Enter Button").GetComponent<Button>();
        string[] levels = { "Easy Button", "Normal Button", "Hard Button" };
        var inventory = Object.FindObjectOfType<Inventory>();
        Assert.IsFalse(training.IsInteractable());
        Assert.IsFalse(enter.IsInteractable());
        training.onClick.Invoke();
        Assert.IsNull(GameObject.Find("Training Panel"));

        Assert.IsTrue(inventory.TryLoad(DeckRules.StarterDeck));
        Assert.IsTrue(training.IsInteractable());
        Assert.IsTrue(enter.IsInteractable());
        training.onClick.Invoke();
        yield return null;
        foreach (string level in levels)
        {
            var button = GameObject.Find(level).GetComponent<Button>();
            Assert.IsTrue(button.IsInteractable(), level);
            var rect = (RectTransform)button.transform;
            var hit = UIHits(rect.TransformPoint(rect.rect.center)).FirstOrDefault().gameObject;
            Assert.AreEqual(button, hit?.GetComponentInParent<Button>(), level);
        }
        Assert.IsNull(GameObject.Find("Training Hint"));
        GameObject.Find("Close Training Button").GetComponent<Button>().onClick.Invoke();
        Assert.IsNull(GameObject.Find("Training Panel"));
        inventory.Content[0].GetComponent<DeckBuildingCard>().ReturnToTable();
        Assert.AreEqual(10, inventory.Content.Length);
        Assert.IsFalse(training.IsInteractable());
        Assert.IsFalse(enter.IsInteractable());
    }

    [UnityTest]
    public IEnumerator HistoryBodyInterceptsBoardInput()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        yield return null;
        var display = Object.FindObjectOfType<DuelDisplay>();
        Assert.IsTrue(display != null, "Missing duel display");
        var history = display.transform.Find("Duel/History") as RectTransform;
        Assert.IsTrue(history != null, "Missing history");
        Canvas.ForceUpdateCanvases();
        Assert.IsTrue(history.gameObject.activeInHierarchy, "History must be visible.");
        var point = history.TransformPoint(history.rect.center);
        Assert.IsTrue(EventSystem.current != null, "Missing event system.");
        Assert.IsTrue(UIHits(point).Count > 0, "History body passes mouse input to the posture selector.");
    }

    [UnityTest]
    public IEnumerator SecondTurnMarkerIsClearOfHand()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        var player = Object.FindObjectOfType<PlayerController>();
        var duel = Object.FindObjectOfType<DuelManager>();
        var view = duel.State;
        view.phase = "Duel";
        view.hand = view.hand.Take(2).ToArray();
        view.request = "Deploy";
        view.canOpen = view.canTurn = true;
        view.slot = 1;
        player.Render(view, true);
        Canvas.ForceUpdateCanvases();
        var marker = Object.FindObjectOfType<PlanCardController>().transform.Find("Turned");
        Assert.IsTrue(marker.gameObject.activeInHierarchy);
        var point = Camera.main.WorldToScreenPoint(marker.position);
        Assert.IsFalse(UIHits(point).Any(hit => hit.gameObject.GetComponentInParent<RoomCard>() != null),
            $"Hand covers the turn marker at {point} on {Screen.width}x{Screen.height}.");
    }

    [UnityTest]
    public IEnumerator ActionButtonsRespectAllowedMovesAndTurnOffWhenWaiting()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        var duel = Object.FindObjectOfType<DuelManager>();
        var choices = GameObject.Find("Duel Display/Postures");
        Assert.IsNotNull(choices);
        Assert.AreEqual(4, choices.GetComponentsInChildren<Button>().Length);
        var view = duel.State;
        view.phase = "Duel";
        view.hand = view.hand.Take(2).ToArray();
        view.request = "Deploy";
        view.slot = 1;
        view.canOpen = true;
        view.canTurn = false;
        var message = new ServerMessage { type = "State", state = view };
        duel.Show(message, true);
        Assert.IsFalse(choices.activeSelf);
        Assert.IsNull(GameObject.Find("Duel Display/꺾기"));
        view.canTurn = true;
        duel.Show(message, true);
        yield return null;
        Canvas.ForceUpdateCanvases();
        foreach (string name in new[] { "공개", "꺾기" })
        {
            var rect = (RectTransform)GameObject.Find("Duel Display/" + name).transform;
            foreach (float x in new[] { -0.45f, 0f, 0.45f })
                foreach (float y in new[] { -0.45f, 0f, 0.45f })
                {
                    Vector2 point = rect.TransformPoint(new Vector2(x * rect.rect.width, y * rect.rect.height));
                    Assert.AreEqual(rect.gameObject, UIHits(point).FirstOrDefault().gameObject,
                        $"{name} at {point} on {Screen.width}x{Screen.height}, center {rect.position}, size {rect.rect}");
                }
        }
        duel.Show(message, false);
        Assert.IsNull(GameObject.Find("Duel Display/공개"));
        Assert.IsNull(GameObject.Find("Duel Display/꺾기"));
    }

    [UnityTest]
    public IEnumerator ClickDoesNotRemovePlanAndSwapAndRecoveryStillWork()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        var player = Object.FindObjectOfType<PlayerController>();
        var duel = Object.FindObjectOfType<DuelManager>();
        Assert.IsNotNull(duel, "Missing duel");
        Assert.IsNotNull(player, "Missing player");
        var state = duel.State;
        Assert.IsNotNull(state, "Missing state");
        state.request = "Plan";
        player.Render(state, true);
        var slots = player.StrategyPlans;
        int second = 1;
        while (state.hand[second] == state.hand[0]) second++;
        Assert.IsTrue(player.Place(0, slots[0]));
        Assert.IsTrue(player.Place(second, slots[2]));
        var card = player.GetCard(0);
        Physics.SyncTransforms();
        Vector2 start = Camera.main.WorldToScreenPoint(slots[0].transform.position);
        Vector2 end = Camera.main.WorldToScreenPoint(slots[2].transform.position);
        Vector2 outside = new(5, 5);
        Assert.AreSame(slots[2], StrategyPlan.UnderPointer(end));
        Assert.IsNull(StrategyPlan.UnderPointer(outside));
        card.SendMessage("BeginDrag", start);
        card.SendMessage("Drag", start);
        card.SendMessage("Drop", outside);
        Assert.AreSame(card, player.GetCard(0));
        card.SendMessage("BeginDrag", start);
        card.SendMessage("Drag", end);
        card.SendMessage("Drop", end);
        Assert.AreEqual(state.hand[0], player.GetCard(2).CardData.ThisCardCode.ToString());
        Assert.AreEqual(state.hand[second], player.GetCard(0).CardData.ThisCardCode.ToString());
        card = player.GetCard(2);
        card.SendMessage("BeginDrag", end);
        card.SendMessage("Drag", outside);
        card.SendMessage("Drop", outside);
        Assert.IsNull(player.GetCard(2));
        Assert.IsTrue(player.Place(0, slots[1]));
    }

    [UnityTest]
    public IEnumerator HandClickOnlyFillsTheNextFreeSlotDuringPlanning()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        var player = Object.FindObjectOfType<PlayerController>();
        var view = Object.FindObjectOfType<DuelManager>().State;
        var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        var card = Object.FindObjectOfType<RoomCard>();
        ExecuteEvents.Execute(card.gameObject, click, ExecuteEvents.pointerClickHandler);
        Assert.IsNull(player.GetCard(0));
        view.request = "Plan";
        player.Render(view, true);
        click.button = PointerEventData.InputButton.Right;
        ExecuteEvents.Execute(card.gameObject, click, ExecuteEvents.pointerClickHandler);
        Assert.IsNull(player.GetCard(0));
        click.button = PointerEventData.InputButton.Left;
        for (int i = 0; i < 3; ++i)
        {
            card = Object.FindObjectOfType<RoomCard>();
            var expected = card.CardData;
            ExecuteEvents.Execute(card.gameObject, click, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(expected, player.GetCard(i).CardData);
        }
        card = Object.FindObjectOfType<RoomCard>();
        ExecuteEvents.Execute(card.gameObject, click, ExecuteEvents.pointerClickHandler);
        Assert.AreEqual(2, Object.FindObjectsOfType<RoomCard>().Length);
    }

    [UnityTest]
    public IEnumerator OnlyPublicReplacementCanBeInspectedWhenOpponentTurns()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        var field = Object.FindObjectOfType<DuelManager>().State.opponent;
        var other = Object.FindObjectOfType<OpponentController>();
        var info = Object.FindObjectOfType<UI.CardTextDisplay>(true);
        field.confirmed = true;
        field.deployments[0] = (int)CardDeployment.Turned;
        field.plans[0] = "OchsAttack";
        var slot = other.StrategyPlans[0];
        slot.Show(field, 0);
        Assert.IsNotNull(info, "Missing detail view");
        var visible = slot.PlacedPlanCardOnTop;
        Assert.IsNotNull(visible, "Missing visible card");
        Assert.IsNotNull(visible.CardData, "Missing visible data");
        Assert.AreEqual("공격 옥스", visible.CardData.DisplayName);
        Assert.IsTrue(info.TrySetDisplayData(visible.gameObject));
        var cards = slot.GetComponentsInChildren<PlanCard>();
        Assert.AreEqual(2, cards.Length);
        var hidden = cards[0] == visible ? cards[1] : cards[0];
        Assert.IsFalse(info.TrySetDisplayData(hidden.gameObject));
    }

    [UnityTest]
    public IEnumerator DuplicateEndKeepsTimeoutReason()
    {
        yield return new EnterPlayMode();
        yield return Begin();
        var room = Object.FindObjectOfType<RoomManager>();
        var view = Object.FindObjectOfType<DuelManager>().State;
        view.phase = "GameOver";
        view.request = "";
        view.requestId = 0;
        view.winner = 0;
        var message = new ServerMessage { type = "End", state = view, message = "선택 제한 시간 초과" };
        room.SendMessage("Receive", message);
        var label = Object.FindObjectOfType<Room.UI.Timer>();
        Assert.IsNotNull(label);
        room.SendMessage("Receive", message);
        Assert.IsTrue(label.isActiveAndEnabled, "Duplicate End removed timeout reason.");
        StringAssert.Contains(message.message, label.GetComponentInChildren<TMPro.TMP_Text>().text);
    }
}
