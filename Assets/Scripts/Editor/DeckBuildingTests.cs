using Card;
using NUnit.Framework;
using Photon.Pun;
using Strategium;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class DeckBuildingTests
{
    [UnitySetUp]
    public IEnumerator OpenStrategium()
    {
        yield return new EnterPlayMode();
        PhotonNetwork.OfflineMode = true;
        AsyncOperation loading = SceneManager.LoadSceneAsync("Strategium");
        while (!loading.isDone) yield return null;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator CloseStrategium()
    {
        PhotonNetwork.OfflineMode = false;
        yield return new ExitPlayMode();
    }

    [Test]
    public void DupliarenCanBeSelectedRemovedAndSelectedAgain()
    {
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
        Assert.AreEqual(3, Inventory.Content.Length);

        DeckBuildingCard first = cards[0];
        first.OnPointerDown(click);
        first.OnPointerClick(click);
        Assert.IsFalse(first.addedToInventory);
        Assert.AreEqual(2, Inventory.Content.Length);

        Inventory inventory = Object.FindObjectOfType<Inventory>();
        PointerEventData drag = new(EventSystem.current) { pointerDrag = first.gameObject };
        for (int i = 0; i < 2; i++)
        {
            first.OnBeginDrag(drag);
            inventory.OnDrop(drag);
            first.OnEndDrag(drag);
            Assert.IsTrue(first.addedToInventory);
            Assert.AreEqual(3, Inventory.Content.Length);
        }
    }
}
