using System.Collections;
using System.Linq;
using Card;
using DG.Tweening;
using NUnit.Framework;
using Strategium;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class CardTableScrollTests
{
    private const int VisibleCount = 14;
    private const float Step = 185f;

    [UnityTearDown]
    public IEnumerator CloseStrategium()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    private static Button FindButton(string name) => GameObject.Find(name).GetComponent<Button>();

    private static CardGenerator[] VisibleSlots(ScrollRect scroll)
    {
        Canvas.ForceUpdateCanvases();
        Rect view = scroll.viewport.rect;
        Vector3[] corners = new Vector3[4];
        return scroll.content.GetComponentsInChildren<CardGenerator>().Where(slot =>
        {
            ((RectTransform)slot.transform).GetWorldCorners(corners);
            Vector2 min = scroll.viewport.InverseTransformPoint(corners[0]);
            Vector2 max = scroll.viewport.InverseTransformPoint(corners[2]);
            if (!view.Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y))) return false;

            // 화면에 걸쳐 있는 카드는 한 장도 잘리지 않아야 한다.
            Assert.GreaterOrEqual(min.x, view.xMin - 0.1f, slot.name);
            Assert.GreaterOrEqual(min.y, view.yMin - 0.1f, slot.name);
            Assert.LessOrEqual(max.x, view.xMax + 0.1f, slot.name);
            Assert.LessOrEqual(max.y, view.yMax + 0.1f, slot.name);
            return true;
        }).ToArray();
    }

    private static IEnumerator LoadExpandedTable()
    {
        // 필터가 새 슬롯도 수집하도록 덱 초기화 전에 두 열을 추가한다.
        void AddColumns(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Strategium") return;
            var slot = Object.FindObjectOfType<CardGenerator>();
            for (int i = 0; i < 4; i++) Object.Instantiate(slot, slot.transform.parent);
        }

        SceneManager.sceneLoaded += AddColumns;
        try
        {
            var loading = SceneManager.LoadSceneAsync("Strategium");
            while (!loading.isDone) yield return null;
            yield return null;
        }
        finally
        {
            SceneManager.sceneLoaded -= AddColumns;
        }
    }

    [UnityTest]
    public IEnumerator ButtonsMoveOneColumnAndReachNewSlots()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;

        var scroll = GameObject.Find("Card Scroll View").GetComponent<ScrollRect>();
        var previous = FindButton("Previous Column Button");
        var next = FindButton("Next Column Button");
        Assert.IsTrue(scroll.horizontal);
        Assert.IsFalse(scroll.vertical);
        var first = VisibleSlots(scroll);
        Assert.AreEqual(VisibleCount, first.Length);
        Assert.AreEqual(7, first.Select(slot => Mathf.RoundToInt(slot.transform.localPosition.x)).Distinct().Count());
        Assert.AreEqual(2, first.Select(slot => Mathf.RoundToInt(slot.transform.localPosition.y)).Distinct().Count());
        Assert.AreEqual(0f, scroll.content.anchoredPosition.x, 0.1f);
        Assert.IsFalse(previous.IsInteractable());

        int count = scroll.content.GetComponentsInChildren<CardGenerator>().Length;
        Assert.AreEqual(count > VisibleCount, next.IsInteractable());

        // 목록이 한 화면에 들어가는 경우에도 한 열을 추가하면 이동할 수 있다.
        Object.Instantiate(first[0], scroll.content);
        var extra = Object.Instantiate(first[1], scroll.content);
        yield return null;
        yield return null;
        Assert.IsTrue(next.IsInteractable());
        int last = (count + 1) / 2 + 1 - VisibleCount / 2;
        for (int column = 1; column <= last; column++)
        {
            next.onClick.Invoke();
            DOTween.Goto(scroll.content, 0.1f, true);
            float offset = -scroll.content.anchoredPosition.x;
            Assert.Greater(offset, Step * (column - 1));
            Assert.Less(offset, Step * column);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(-Step * column, scroll.content.anchoredPosition.x, 0.1f);
        }
        Assert.IsFalse(next.IsInteractable());
        CollectionAssert.Contains(VisibleSlots(scroll), extra);
        Assert.IsTrue(previous.IsInteractable());
        previous.onClick.Invoke();
        Assert.IsTrue(DOTween.IsTweening(scroll.content));
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.AreEqual(-Step * (last - 1), scroll.content.anchoredPosition.x, 0.1f);
    }

    [UnityTest]
    public IEnumerator ChangingCardTypeReturnsToFirstColumn()
    {
        yield return new EnterPlayMode();
        yield return LoadExpandedTable();

        var scroll = Object.FindObjectOfType<CardTableScroll>().GetComponent<ScrollRect>();
        var next = FindButton("Next Column Button");
        foreach (string filter in new[] { "Attack Filter", "Action Filter" })
        {
            next.onClick.Invoke();
            next.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(-2 * Step, scroll.content.anchoredPosition.x, 0.1f);
            FindButton("Previous Column Button").onClick.Invoke();
            FindButton(filter).onClick.Invoke();
            Assert.IsFalse(DOTween.IsTweening(scroll.content));
            yield return null;
            Assert.AreEqual(0f, scroll.content.anchoredPosition.x, 0.1f);
            Assert.IsFalse(FindButton("Previous Column Button").IsInteractable());
            int count = scroll.content.GetComponentsInChildren<CardGenerator>().Length;
            Assert.AreEqual(Mathf.Min(VisibleCount, count), VisibleSlots(scroll).Length);
            Assert.AreEqual(count > VisibleCount, next.IsInteractable());
            FindButton("All Filter").onClick.Invoke();
            yield return null;
            Assert.IsTrue(next.IsInteractable());
            Assert.AreEqual(VisibleCount, VisibleSlots(scroll).Length);
        }
    }

    [UnityTest]
    public IEnumerator HorizontalCardDragScrollsOneColumnWithoutAddingToDeck()
    {
        yield return new EnterPlayMode();
        yield return LoadExpandedTable();

        var scroll = Object.FindObjectOfType<CardTableScroll>().GetComponent<ScrollRect>();
        var inventory = Object.FindObjectOfType<Inventory>();
        var slot = VisibleSlots(scroll)[4];
        var card = slot.GetComponentInChildren<DeckBuildingCard>();
        var rect = (RectTransform)card.transform;
        Vector2 start = rect.TransformPoint(rect.rect.center);
        PointerEventData drag = new(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            eligibleForClick = true,
            pointerDrag = card.gameObject,
            pressPosition = start,
            position = start + Vector2.left * 20f
        };

        FindButton("Next Column Button").onClick.Invoke();
        card.OnPointerDown(drag);
        card.OnBeginDrag(drag);
        Assert.IsFalse(DOTween.IsTweening(scroll.content));
        Assert.AreEqual(scroll.gameObject, drag.pointerDrag);
        Assert.IsFalse(drag.eligibleForClick);
        drag.dragging = true;
        drag.position = start + Vector2.left * 400f;
        ExecuteEvents.Execute(drag.pointerDrag, drag, ExecuteEvents.dragHandler);
        Assert.Less(scroll.content.anchoredPosition.x, 0f);
        inventory.OnDrop(drag);
        ExecuteEvents.Execute(drag.pointerDrag, drag, ExecuteEvents.endDragHandler);
        yield return null;

        Assert.AreEqual(-Step, scroll.content.anchoredPosition.x, 0.1f);
        Assert.AreEqual(slot.transform, card.transform.parent);
        Assert.IsFalse(card.addedToInventory);
        Assert.IsEmpty(inventory.Content);
    }
}
