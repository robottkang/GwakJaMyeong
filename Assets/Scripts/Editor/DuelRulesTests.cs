using Card;
using NUnit.Framework;
using Room;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class DuelRulesTests
{
    [UnitySetUp]
    public IEnumerator OpenRoom()
    {
        yield return new EnterPlayMode();
        AsyncOperation loading = SceneManager.LoadSceneAsync("Room");
        while (!loading.isDone) yield return null;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator CloseRoom()
    {
        yield return new ExitPlayMode();
    }

    private PlanCard PlaceCard(FieldController field, CardData.CardCode code)
    {
        GameObject obj = ObjectPool.GetObject("Card Pool");
        PlanCard card = obj.GetComponent<PlanCard>();
        card.Initialize(code, field);
        field.PlaceCard(obj);
        return card;
    }

    [Test]
    public void OpenAttackDealsDamageOnceAndDisabledCardSkipsItsAttack()
    {
        PlanCard attack = PlaceCard(PlayerController.Instance, CardData.CardCode.Jonhau);
        PlanCard response = PlaceCard(OpponentController.Instance, CardData.CardCode.Rangote);
        attack.Open();
        response.Open();

        attack.Clash().GetAwaiter().GetResult();
        response.Clash().GetAwaiter().GetResult();

        Assert.AreEqual(10 - attack.CardData.Damage, OpponentController.Instance.Hp);
        Assert.AreEqual(10, PlayerController.Instance.Hp);
        Assert.IsTrue(response.Disabled);
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void KrumphauChecksTwoDamageAndSkipsMissingNextSlot(int damageBuff, bool invalidated)
    {
        int lastSlot = PlayerController.Instance.StrategyPlans.Length - 1;
        typeof(DuelManager).GetProperty(nameof(DuelManager.StrategyPlanOrder)).SetValue(null, lastSlot);
        PlanCard attack = PlaceCard(OpponentController.Instance, CardData.CardCode.Rangote);
        PlanCard response = PlaceCard(PlayerController.Instance, CardData.CardCode.Krumphau);
        Assert.AreEqual(2, attack.CardData.Damage);
        attack.DamageBuff = damageBuff;
        attack.Open();
        response.Open();

        Assert.AreEqual(invalidated, attack.Invalidated);
        Assert.IsFalse(response.Invalidated);
        response.Clash().GetAwaiter().GetResult();
    }

    private class LobbyRoom : Photon.Realtime.RoomInfo
    {
        public LobbyRoom(string name) : base(name, new ExitGames.Client.Photon.Hashtable()) { }
    }

    [UnityTest]
    public IEnumerator RoomListKeepsUnchangedRoomsAndFiltersByName()
    {
        AsyncOperation loading = SceneManager.LoadSceneAsync("Lobby");
        while (!loading.isDone) yield return null;
        yield return null;

        Lobby.LobbyManager lobby = Object.FindObjectOfType<Lobby.LobbyManager>();
        var first = new LobbyRoom("Alpha");
        var second = new LobbyRoom("Beta");
        lobby.OnRoomListUpdate(new System.Collections.Generic.List<Photon.Realtime.RoomInfo> { first });
        lobby.OnRoomListUpdate(new System.Collections.Generic.List<Photon.Realtime.RoomInfo> { second });
        Assert.AreEqual(2, Object.FindObjectsOfType<Lobby.RoomItem>().Length);

        TMPro.TMP_InputField search = Object.FindObjectOfType<TMPro.TMP_InputField>();
        search.text = "BET";
        lobby.SearchRoom(search);
        var items = Object.FindObjectsOfType<Lobby.RoomItem>();
        Assert.AreEqual(1, items.Length);
        Assert.AreEqual("Beta", items[0].GetComponentInChildren<TMPro.TextMeshProUGUI>().text);

        second.RemovedFromList = true;
        lobby.OnRoomListUpdate(new System.Collections.Generic.List<Photon.Realtime.RoomInfo> { second });
        Assert.IsEmpty(Object.FindObjectsOfType<Lobby.RoomItem>());
        search.text = string.Empty;
        lobby.SearchRoom(search);
        Assert.AreEqual(1, Object.FindObjectsOfType<Lobby.RoomItem>().Length);
    }

    [Test]
    public void LethalDamageEndsGameOnceAndStopsLaterDamageAndPhases()
    {
        DuelManager duel = DuelManager.Instance;
        int losses = 0;
        int wins = 0;
        duel.OnLose.AddListener(() => losses++);
        duel.OnWin.AddListener(() => wins++);
        PlayerController.Instance.ApplyDamage(10);
        OpponentController.Instance.ApplyDamage(10);
        duel.EndGame(PlayerController.Instance);
        PhaseManager.ChangeNextPhase();

        Assert.AreEqual(1, losses);
        Assert.AreEqual(0, wins);
        Assert.AreEqual(10, OpponentController.Instance.Hp);
        Assert.AreEqual(Phase.GameOver, PhaseManager.CurrentPhase);
    }
}
