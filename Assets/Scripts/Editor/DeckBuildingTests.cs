using Card;
using Cysharp.Threading.Tasks;
using Button = UnityEngine.UI.Button;
using NUnit.Framework;
using Strategium;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class DeckBuildingTests
{
    [UnityTearDown]
    public IEnumerator CloseStrategium()
    {
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator DupliarenCanBeSelectedRemovedAndSelectedAgain()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;

        DeckBuildingCard[] cards = Object.FindObjectsOfType<DeckBuildingCard>()
            .Where(card => card.CardData.ThisCardCode == CardData.CardCode.Dupliaren).ToArray();
        Assert.AreEqual(3, cards.Length);

        PointerEventData click = new(EventSystem.current) { button = PointerEventData.InputButton.Left };
        foreach (DeckBuildingCard card in cards)
        {
            Assert.IsNotNull(card.CardData.CardSprite);
            card.OnPointerDown(click);
            card.OnPointerClick(click);
        }
        Assert.AreEqual(3, Object.FindObjectOfType<Inventory>().Content.Length);

        DeckBuildingCard first = cards[0];
        first.OnPointerDown(click);
        first.OnPointerClick(click);
        Assert.IsFalse(first.addedToInventory);
        Assert.AreEqual(2, Object.FindObjectOfType<Inventory>().Content.Length);

        Inventory inventory = Object.FindObjectOfType<Inventory>();
        PointerEventData drag = new(EventSystem.current) { pointerDrag = first.gameObject };
        for (int i = 0; i < 2; i++)
        {
            first.OnBeginDrag(drag);
            inventory.OnDrop(drag);
            first.OnEndDrag(drag);
            Assert.IsTrue(first.addedToInventory);
            Assert.AreEqual(3, Object.FindObjectOfType<Inventory>().Content.Length);
        }
    }

    [UnityTest]
    public IEnumerator DraggedCardStaysAboveDeckButtonsAndReleasesOnDrop()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;

        var inventory = Object.FindObjectOfType<Inventory>();
        var card = Object.FindObjectOfType<DeckBuildingCard>();
        var image = card.GetComponent<UnityEngine.UI.Image>();
        var slot = card.transform.parent;
        var button = GameObject.Find("Deck Management Button").GetComponent<Button>();
        var rect = button.image.rectTransform;

        // 목록에서 덱으로, 다시 덱에서 목록으로 드래그하는 두 경로를 확인한다.
        for (int i = 0; i < 2; i++)
        {
            var drag = new PointerEventData(EventSystem.current)
            {
                pointerDrag = card.gameObject,
                pressPosition = card.transform.position,
                position = (Vector2)card.transform.position + Vector2.down * (i == 0 ? 10 : -10)
            };
            card.OnBeginDrag(drag);
            drag.position = rect.TransformPoint(rect.rect.center);
            card.OnDrag(drag);
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, drag.position));
            Assert.IsFalse(image.raycastTarget);
            Assert.IsFalse(image.canvasRenderer.cull);
            Assert.AreSame(button.image.canvas, image.canvas);
            foreach (var graphic in button.GetComponentsInChildren<UnityEngine.UI.Graphic>())
                Assert.Greater(image.depth, graphic.depth);

            if (i == 0)
            {
                var deck = (RectTransform)inventory.transform;
                drag.position = deck.TransformPoint(deck.rect.center);
                card.OnDrag(drag);
                inventory.OnDrop(drag);
            }
            card.OnEndDrag(drag);
            yield return null;
            Assert.IsTrue(image.raycastTarget);
            Assert.AreEqual(i == 0 ? inventory.transform : slot, card.transform.parent);
        }
        Assert.IsEmpty(inventory.Content);
    }

    [UnityTest]
    public IEnumerator TypeFiltersAndClearKeepTheSamePhysicalCards()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;

        Button enter = GameObject.Find("Enter Button").GetComponent<Button>();
        Assert.IsFalse(enter.interactable);
        var slots = Object.FindObjectsOfType<CardGenerator>();
        var cards = Object.FindObjectsOfType<DeckBuildingCard>();
        Assert.IsNotEmpty(slots);
        Assert.AreEqual(slots.Length * DeckRules.CopyLimit, cards.Length);
        GameObject.Find("Attack Filter").GetComponent<Button>().onClick.Invoke();
        CollectionAssert.AreEquivalent(slots.Where(slot => slot.CardData.IsAttack), Object.FindObjectsOfType<CardGenerator>());
        GameObject.Find("Action Filter").GetComponent<Button>().onClick.Invoke();
        CollectionAssert.AreEquivalent(slots.Where(slot => !slot.CardData.IsAttack), Object.FindObjectsOfType<CardGenerator>());

        Assert.IsTrue(Object.FindObjectOfType<Inventory>().TryLoad(DeckRules.StarterDeck));
        yield return null;

        CollectionAssert.AreEquivalent(DeckRules.StarterDeck, Object.FindObjectOfType<Inventory>().Codes);
        Assert.IsTrue(enter.interactable);
        Assert.AreEqual(11, Object.FindObjectOfType<Inventory>().transform.childCount);
        Assert.IsTrue(Object.FindObjectOfType<Inventory>().Content.All(card => card.activeInHierarchy));
        Assert.AreEqual(11, Object.FindObjectOfType<Inventory>().Content.Distinct().Count());

        string[] invalid = DeckRules.StarterDeck;
        invalid[0] = nameof(CardData.CardCode.OchsAttack);
        Assert.IsFalse(Object.FindObjectOfType<Inventory>().TryLoad(invalid));
        CollectionAssert.AreEquivalent(DeckRules.StarterDeck, Object.FindObjectOfType<Inventory>().Codes);

        Button clear = GameObject.Find("Clear Deck Button").GetComponent<Button>();
        clear.onClick.Invoke();
        Assert.IsTrue(Object.FindObjectOfType<DeckManager>().IsUsingEscape);
        GameObject.Find("Cancel Button").GetComponent<Button>().onClick.Invoke();
        Assert.IsFalse(Object.FindObjectOfType<DeckManager>().IsUsingEscape);
        Assert.AreEqual(11, Object.FindObjectOfType<Inventory>().Content.Length);
        clear.onClick.Invoke();
        GameObject.Find("Confirm Button").GetComponent<Button>().onClick.Invoke();
        Assert.IsEmpty(Object.FindObjectOfType<Inventory>().Content);
        Assert.IsFalse(enter.interactable);
        GameObject.Find("All Filter").GetComponent<Button>().onClick.Invoke();
        yield return null;

        CollectionAssert.AreEquivalent(slots, Object.FindObjectsOfType<CardGenerator>());
        CollectionAssert.AreEquivalent(cards, Object.FindObjectsOfType<DeckBuildingCard>());
        foreach (var slot in slots)
            Assert.AreEqual(DeckRules.CopyLimit, slot.GetComponentsInChildren<DeckBuildingCard>().Length);
    }

    [UnityTest]
    public IEnumerator LocalServerPreservesNamesAndDecks()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;

        if (System.Environment.GetEnvironmentVariable("GWAK_TEST_SERVER") != "1")
            Assert.Ignore("Set GWAK_TEST_SERVER=1 to test the local deck server.");

        UniTask task = CheckLocalServer();
        while (!task.Status.IsCompleted()) yield return null;
        task.GetAwaiter().GetResult();
    }

    private async UniTask CheckLocalServer()
    {
        DeckService service = new(Object.FindObjectOfType<Inventory>().destroyCancellationToken);
        string name = "테스트 덱 " + System.Guid.NewGuid().ToString("N").Substring(0, 12);
        string copy = name + " 복사";
        string owned = null;
        bool copied = false;
        try
        {
            SavedDeck saved = await service.Save(name, DeckRules.StarterDeck);
            owned = name;
            Assert.AreEqual(name, saved.name);
            CollectionAssert.AreEquivalent(DeckRules.StarterDeck, saved.cards);
            Assert.IsTrue((await service.List()).Any(deck => deck.name == name));

            try
            {
                await service.Save(name, saved.cards);
                Assert.Fail("A new deck must not overwrite an existing name.");
            }
            catch (DeckService.Error) { }

            SavedDeck loaded = await service.Load(name);
            CollectionAssert.AreEquivalent(DeckRules.StarterDeck, loaded.cards);
            await service.Save(copy, loaded.cards);
            copied = true;
            SavedDeck renamed = await service.Rename(name, name + " 수정");
            owned = renamed.name;
            CollectionAssert.AreEquivalent(loaded.cards, renamed.cards);
            await service.Delete(copy);
            copied = false;
            await service.Delete(owned);
            owned = null;
            Assert.IsFalse((await service.List()).Any(deck => deck.name.StartsWith(name)));
        }
        finally
        {
            if (copied) await service.Delete(copy);
            if (owned != null) await service.Delete(owned);
        }
    }
}

public class DeckRulesTests
{
    [TestCase("  초보자 덱 01-A_1  ", true)]
    [TestCase("", false)]
    [TestCase("    ", false)]
    [TestCase("덱/이름", false)]
    [TestCase("1234567890123456789012345", false)]
    public void DeckNamesMatchTheServerRules(string input, bool valid)
    {
        Assert.AreEqual(valid, DeckRules.TryName(input, out string name));
        if (valid) Assert.AreEqual(input.Trim(), name);
    }

    [Test]
    public void SharingRequiresExactlyElevenValidCardsAndAtMostThreeCopies()
    {
        string[] cards = DeckRules.StarterDeck;
        Assert.IsTrue(DeckRules.TryDecode(DeckRules.Encode(cards), out string[] restored));
        CollectionAssert.AreEqual(cards, restored);
        Assert.IsFalse(DeckRules.TryDecode("GJM1/Jonhau", out _));
        Assert.IsFalse(DeckRules.IsValid(cards.Append("Haeng").ToArray()));
        cards[2] = cards[0];
        Assert.IsTrue(DeckRules.IsValid(cards));
        cards[3] = cards[0];
        Assert.IsFalse(DeckRules.IsValid(cards));
        foreach (string invalid in new[] { "OchsAttack", "0", "haeng", "Unknown", null })
        {
            cards[3] = invalid;
            Assert.IsFalse(DeckRules.IsValid(cards));
        }
    }
}
