using System.Collections;
using System.Linq;
using Card;
using Lobby;
using NUnit.Framework;
using Room;
using Room.UI;
using Strategium;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class SceneLayoutTests
{
    [TestCase("Strategium", typeof(DeckManager), "training", "trainingPanel", "closeTraining", "cardScroll", "cardTable", "board", "dialog")]
    [TestCase("Lobby", typeof(LobbyManager), "refreshButton", "searchInput", "roomItemPrefab", "roomViewContent")]
    [TestCase("Room", typeof(DuelDisplay), "panel", "history", "postureRow", "notice")]
    public void FixedControlsAreSavedInScene(string name, System.Type type, params string[] fields)
    {
        string path = $"Assets/Scenes/{name}.unity";
        var scene = SceneManager.GetSceneByPath(path);
        bool wasOpen = scene.IsValid();
        bool wasLoaded = scene.isLoaded;
        if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var roots = scene.GetRootGameObjects();
            var owner = roots.SelectMany(root => root.GetComponentsInChildren(type, true)).Single();
            using var view = new SerializedObject(owner);
            foreach (string field in fields)
                Assert.IsNotNull(view.FindProperty(field)?.objectReferenceValue, $"{name} / {field}");

            if (name == "Room")
            {
                var stacks = roots.SelectMany(root => root.GetComponentsInChildren<CardStackController>(true)).ToArray();
                var decks = stacks.Where(stack => stack.CardObjects.Any(card => card.activeSelf)).ToArray();
                Assert.AreEqual(2, decks.Length);
                foreach (var deck in decks)
                    Assert.AreEqual(DeckRules.CardCount, deck.CardObjects.Count(card => card.activeSelf));
            }

            if (name != "Strategium") return;
            foreach (var item in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                Assert.IsFalse(item.name.Any(c => c >= '가' && c <= '힣'), item.name);

            var layout = roots.Single(root => root.name == "UI Canvas").transform.Find("Deck Layout");
            var buttons = layout.GetComponentsInChildren<Button>()
                .Select(button => (RectTransform)button.transform).OrderBy(rect => rect.anchoredPosition.x).ToArray();
            float filterY = ((RectTransform)layout.Find("All Filter")).anchoredPosition.y;
            CollectionAssert.AreEqual(new[] { "All Filter", "Attack Filter", "Action Filter" },
                buttons.Where(rect => Mathf.Approximately(rect.anchoredPosition.y, filterY)).Select(rect => rect.name));
            CollectionAssert.AreEqual(new[] { "Profile Button", "Training Button", "Enter Button" },
                buttons.Where(rect => rect.anchoredPosition.y > filterY).Select(rect => rect.name));

            var slots = roots.SelectMany(root => root.GetComponentsInChildren<CardGenerator>(true)).ToArray();
            Assert.IsNotEmpty(slots);
            foreach (var slot in slots)
            {
                Assert.IsNotNull(slot.CardData);
                Assert.AreEqual(1, slot.GetComponentsInChildren<DeckBuildingCard>(true).Length);
            }
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(scene, !wasOpen);
        }
    }

    [UnityTearDown]
    public IEnumerator CloseGame()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator DeckInitializationKeepsEditedLayoutAndImages()
    {
        yield return new EnterPlayMode();
        yield return CheckDeck();
    }

    private static IEnumerator CheckDeck()
    {
        RectTransform button = null;
        Image backdrop = null;
        Sprite sprite = null;
        Vector2 position = default;
        Transform parent = null;

        // 씬을 읽은 직후 Start가 실행되기 전에 버튼 위치와 배경을 바꾼다.
        void Customize(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Strategium") return;
            button = GameObject.Find("Enter Button").GetComponent<RectTransform>();
            parent = button.parent;
            position = button.anchoredPosition + new Vector2(13, -7);
            button.anchoredPosition = position;
            backdrop = GameObject.Find("Card Table Canvas/Background").GetComponent<Image>();
            sprite = Object.FindObjectOfType<CardGenerator>().CardData.CardSprite;
            backdrop.sprite = sprite;
        }

        SceneManager.sceneLoaded += Customize;
        try
        {
            var loading = SceneManager.LoadSceneAsync("Strategium");
            while (!loading.isDone) yield return null;
            yield return null;
            Assert.IsNotNull(sprite);
            Assert.AreEqual(parent, button.parent);
            Assert.AreEqual(position, button.anchoredPosition);
            Assert.AreEqual(sprite, backdrop.sprite);
            foreach (var slot in Object.FindObjectsOfType<CardGenerator>())
            {
                var cards = slot.GetComponentsInChildren<DeckBuildingCard>();
                Assert.AreEqual(DeckRules.CopyLimit, cards.Length);
                Assert.IsTrue(cards.All(card => card.CardData == slot.CardData));
                int badge = slot.transform.Find("Count").GetSiblingIndex();
                Assert.IsTrue(cards.All(card => card.transform.GetSiblingIndex() < badge));
            }
        }
        finally
        {
            SceneManager.sceneLoaded -= Customize;
        }
    }
}
