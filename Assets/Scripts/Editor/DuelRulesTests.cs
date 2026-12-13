using Card;
using Card.Posture;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Room;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public abstract class RoomTest
{
    [UnityTearDown]
    public IEnumerator CloseRoom()
    {
        yield return new ExitPlayMode();
    }

    protected PlanCard PlaceCard(FieldController field, CardData.CardCode? code, int? slot = null)
    {
        GameObject obj = ObjectPool.GetObject("Card Pool");
        PlanCard card = obj.GetComponent<PlanCard>();
        if (code.HasValue)
            card.Initialize(code.Value, field);
        else
            card.Initialize((CardData)null, field);

        field.StrategyPlans[slot ?? DuelManager.StrategyPlanOrder].PlaceCard(obj);
        return card;
    }
}

public class DuelRulesTests : RoomTest
{
    [UnitySetUp]
    public IEnumerator OpenRoom()
    {
        yield return new EnterPlayMode();
        AsyncOperation loading = SceneManager.LoadSceneAsync("Room");
        while (!loading.isDone) yield return null;
        yield return null;
    }

    private void SetSlot(int index)
    {
        DuelManager.Instance.State.StrategyPlanOrder = index;
    }

    [Test]
    public void OpenAttackDealsDamageOnceAndDisabledCardSkipsItsAttack()
    {
        PlanCard attack = PlaceCard(PlayerController.Instance, CardData.CardCode.Jonhau);
        PlanCard response = PlaceCard(OpponentController.Instance, CardData.CardCode.Rangote);
        OpponentController.Instance.PostureCtrl.PostureCard.CurrentPosture = PostureType.Ochs;
        attack.Open();
        response.Open();

        attack.CalculateDamage().GetAwaiter().GetResult();
        response.CalculateDamage().GetAwaiter().GetResult();

        Assert.AreEqual(10 - attack.CardData.Damage, OpponentController.Instance.Hp);
        Assert.AreEqual(10, PlayerController.Instance.Hp);
        Assert.IsTrue(response.Disabled);
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void KrumphauChecksTwoDamageAndSkipsMissingNextSlot(int damageBuff, bool invalidated)
    {
        SetSlot(PlayerController.Instance.StrategyPlans.Length - 1);
        PlanCard attack = PlaceCard(OpponentController.Instance, CardData.CardCode.Rangote);
        PlanCard response = PlaceCard(PlayerController.Instance, CardData.CardCode.Krumphau);
        Assert.AreEqual(2, attack.CardData.Damage);
        attack.DamageBuff = damageBuff;
        OpponentController.Instance.PostureCtrl.PostureCard.CurrentPosture = PostureType.Ochs;
        attack.Open();
        response.Open();

        Assert.AreEqual(invalidated, attack.Invalidated);
        Assert.IsFalse(response.Invalidated);
        response.Clash().GetAwaiter().GetResult();
    }

    [Test]
    public void JohnhootProtectsTheNextCardThroughReveal()
    {
        PlanCard action = PlaceCard(PlayerController.Instance, CardData.CardCode.Johnhoot);
        PlanCard next = PlaceCard(PlayerController.Instance, null, 1);
        PlanCard other = PlaceCard(OpponentController.Instance, CardData.CardCode.Jonhau);
        action.Open();
        action.Clash().GetAwaiter().GetResult();

        Assert.IsNull(next.CardData);
        next.Reveal(other.CardData);
        Assert.AreEqual(1, next.DamageBuff);
        Assert.IsFalse(next.CanInvalidate);
    }

    [Test]
    public void ConsecutiveDupliarenBlocksTurningWithoutCopyingItself()
    {
        for (int slot = 0; slot < 2; slot++)
        {
            SetSlot(slot);
            PlanCard copy = PlaceCard(PlayerController.Instance, CardData.CardCode.Dupliaren);
            PlanCard hidden = PlaceCard(OpponentController.Instance, null);
            copy.Open();

            Assert.IsFalse(hidden.CanTurn);
            Assert.AreSame(copy, PlayerController.Instance.CurrentCard);
            Assert.IsNull(hidden.CardData);
        }
    }

    [Test]
    public void DuhbacelResistsInvalidationIndependentlyInEachSlot()
    {
        PlayerController.Instance.PostureCtrl.PostureCard.CurrentPosture = PostureType.Ochs;
        for (int slot = 0; slot < 2; slot++)
        {
            SetSlot(slot);
            PlanCard attack = PlaceCard(PlayerController.Instance, CardData.CardCode.Duhbacel);
            PlanCard response = PlaceCard(OpponentController.Instance, CardData.CardCode.Krumphau);
            attack.Open();
            response.Open();

            Assert.IsFalse(attack.Invalidated);
            Assert.AreEqual(2, attack.DamageBuff);
        }
    }

    [Test]
    public void ShulschelReducesAndReflectsDamageAndBuffsTheNextHiddenStab()
    {
        PlayerController player = PlayerController.Instance;
        OpponentController opponent = OpponentController.Instance;
        opponent.PostureCtrl.PostureCard.CurrentPosture = PostureType.Ochs;
        PlanCard defense = PlaceCard(player, CardData.CardCode.Shulschel);
        PlanCard next = PlaceCard(player, null, 1);
        PlanCard attack = PlaceCard(opponent, CardData.CardCode.Rangote);
        defense.Open();
        attack.Open();
        attack.CalculateDamage().GetAwaiter().GetResult();

        Assert.AreEqual(PostureType.Pflug, player.PostureCtrl.CurrentPosture);
        Assert.AreEqual(9, player.Hp);
        Assert.AreEqual(9, opponent.Hp);
        Assert.IsNull(next.CardData);
        Assert.AreEqual(2, next.StabBuff);
    }

    [Test]
    public void AttackRequiresItsPostureWhileActionCanOpenFromAnyPosture()
    {
        PlanCard attack = PlaceCard(PlayerController.Instance, CardData.CardCode.Jonhau);
        PlanCard action = PlaceCard(OpponentController.Instance, CardData.CardCode.Krumphau);

        Assert.IsTrue(attack.CanOpen(PostureType.VomTag));
        Assert.IsFalse(attack.CanOpen(PostureType.Alber));
        Assert.IsTrue(action.CanOpen(PostureType.Alber));
        attack.Disable();
        Assert.IsFalse(attack.CanOpen(PostureType.VomTag));
    }

    [Test]
    public void DupliarenVerifiesTheTurnedCardBeforeCopyingIt()
    {
        OpponentController opponent = OpponentController.Instance;
        PlanCommitment plan = new(PhaseManager.TurnCount, new[]
        {
            CardData.CardCode.Jonhau, CardData.CardCode.Dupliaren, CardData.CardCode.Haeng
        });
        opponent.PlacePlanCards(plan.Hashes);
        opponent.ApplyDeployment(new CardPlay { deployment = CardDeployment.Turned });
        opponent.PostureCtrl.ChangePosture(PostureType.VomTag);

        SetSlot(1);
        PlanCard target = PlaceCard(PlayerController.Instance, null);
        PlanCard original = opponent.CurrentCard;
        CardPlay play = new()
        {
            deployment = CardDeployment.Opened,
            proofs = new[] { plan.Reveal(1), plan.Reveal(2) }
        };
        Assert.Throws<System.InvalidOperationException>(() => opponent.ApplyDeployment(play));
        Assert.IsNull(original.CardData);

        play.proofs[1] = plan.Reveal(0);
        opponent.ApplyDeployment(play);

        Assert.AreSame(original, opponent.StrategyPlans[1].FirstPlacedPlanCard);
        Assert.AreEqual(CardData.CardCode.Dupliaren, original.CardData.ThisCardCode);
        Assert.AreEqual(CardData.CardCode.Jonhau, opponent.CurrentCard.CardData.ThisCardCode);
        Assert.IsTrue(opponent.CurrentCard.IsActiveAttack);
        Assert.IsFalse(target.CanTurn);
        Assert.IsNull(opponent.GetCard(0).CardData);
        Assert.IsNull(opponent.GetCard(2).CardData);
    }

    [Test]
    public void BoudunUndoesTurnedOchsAndMatchesTheChosenPosture()
    {
        PlayerController player = PlayerController.Instance;
        OpponentController opponent = OpponentController.Instance;
        PlanCard action = PlaceCard(player, CardData.CardCode.Boudun);
        PlanCard hidden = PlaceCard(opponent, null);
        PostureType previous = opponent.PostureCtrl.CurrentPosture;
        action.Open();
        hidden.Turn();
        Assert.IsTrue(opponent.PostureCtrl.CanChoose(PostureType.Ochs));
        opponent.PostureCtrl.ChangePosture(PostureType.Ochs);
        PlanCard ochs = opponent.CurrentCard;
        Assert.AreEqual(CardData.CardCode.OchsAttack, ochs.CardData.ThisCardCode);

        action.ClashStart().GetAwaiter().GetResult();
        Assert.IsTrue(ochs.Invalidated);
        Assert.AreEqual(previous, opponent.PostureCtrl.CurrentPosture);

        action.Clash().GetAwaiter().GetResult();
        Assert.IsTrue(player.PostureCtrl.CanChoose(PostureType.Alber));
        player.PostureCtrl.ChangePosture(PostureType.Alber);
        action.ClashEnd().GetAwaiter().GetResult();
        Assert.AreEqual(PostureType.Alber, opponent.PostureCtrl.CurrentPosture);
    }

    [TestCase(CardData.CardCode.Shilhau, true)]
    [TestCase(CardData.CardCode.Johnhoot, false)]
    public void ZverkhauOnlyInvalidatesAttacksFromVomTag(CardData.CardCode code, bool invalidated)
    {
        PlayerController.Instance.PostureCtrl.PostureCard.CurrentPosture = PostureType.Ochs;
        OpponentController.Instance.PostureCtrl.PostureCard.CurrentPosture = PostureType.VomTag;
        PlanCard attack = PlaceCard(PlayerController.Instance, CardData.CardCode.Zverkhau);
        PlanCard response = PlaceCard(OpponentController.Instance, code);
        attack.Open();
        response.Open();

        Assert.AreEqual(invalidated, response.Invalidated);
    }

    [Test]
    public void VelpurenOnlyOffersPostureSelectionAfterResistingInvalidation()
    {
        PlayerController player = PlayerController.Instance;
        PlanCard attack = PlaceCard(player, CardData.CardCode.Velpuren);
        PlanCard defense = PlaceCard(OpponentController.Instance, CardData.CardCode.Krumphau);
        attack.Open();
        Assert.IsFalse(defense.CanTurn);
        defense.Open();
        Assert.IsTrue(attack.ResistedInvalidation);
        Assert.IsFalse(attack.Invalidated);

        attack.CalculateDamage().GetAwaiter().GetResult();
        attack.Clash().GetAwaiter().GetResult();
        Assert.IsTrue(player.PostureCtrl.CanChoose(PostureType.VomTag));
        player.PostureCtrl.ChangePosture(PostureType.VomTag);

        SetSlot(1);
        PlanCard next = PlaceCard(player, CardData.CardCode.Velpuren);
        PlaceCard(OpponentController.Instance, null);
        next.Open();
        next.Clash().GetAwaiter().GetResult();
        Assert.IsFalse(player.PostureCtrl.IsPostureChanging);
    }

    [Test]
    public void DupliarenCannotCopyAnAttackFromTheWrongPosture()
    {
        PlayerController player = PlayerController.Instance;
        PlaceCard(player, CardData.CardCode.Jonhau).Open();
        SetSlot(1);

        player.PostureCtrl.ChangePosture(PostureType.Alber);
        PlanCard copy = PlaceCard(player, CardData.CardCode.Dupliaren);
        PlanCard other = PlaceCard(OpponentController.Instance, null);
        copy.Open();
        Assert.AreSame(copy, player.CurrentCard);
        Assert.IsFalse(other.CanTurn);
        Assert.IsFalse(copy.IsActiveAttack);
    }

    [Test]
    public void DupliarenUsesAFreshCopyOfThePreviousAction()
    {
        PlayerController player = PlayerController.Instance;
        PlanCard previous = PlaceCard(player, CardData.CardCode.Johnhoot);
        previous.Open();
        previous.Disable();

        SetSlot(1);
        PlanCard copy = PlaceCard(player, CardData.CardCode.Dupliaren);
        PlanCard next = PlaceCard(player, CardData.CardCode.Rangote, 2);
        PlaceCard(OpponentController.Instance, null);
        copy.Open();
        Assert.AreEqual(CardData.CardCode.Johnhoot, player.CurrentCard.CardData.ThisCardCode);
        Assert.IsTrue(player.CurrentCard.IsOpened);
        player.CurrentCard.Clash().GetAwaiter().GetResult();
        Assert.AreEqual(1, next.DamageBuff);
        Assert.IsFalse(next.CanInvalidate);
        Assert.IsTrue(previous.Disabled);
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

// Unity Test Framework 1.1에서 코루틴마다 직접 플레이 모드에 진입해야 연속 실행 시 본문을 건너뛰지 않는다.
public class DuelFlowTests : RoomTest
{
    private int results;

    private class LobbyRoom : Photon.Realtime.RoomInfo
    {
        public LobbyRoom(string name) : base(name, new ExitGames.Client.Photon.Hashtable()) { }
    }

    [UnityTest]
    public IEnumerator SecondAttackDisablesJohnhootBeforeItsActionEffect()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Room");
        yield return null;

        PlayerController player = PlayerController.Instance;
        OpponentController opponent = OpponentController.Instance;
        player.PostureCtrl.PostureCard.CurrentPosture = PostureType.Alber;
        opponent.PostureCtrl.PostureCard.CurrentPosture = PostureType.Ochs;
        PlanCard action = PlaceCard(player, CardData.CardCode.Johnhoot);
        PlanCard next = PlaceCard(player, CardData.CardCode.Jonhau, 1);
        PlanCard attack = PlaceCard(opponent, CardData.CardCode.Rangote);
        action.Open();
        attack.Open();

        UniTask clash = DuelManager.Instance.ResolveClash(action, attack);
        for (int i = 0; i < 60 && !clash.Status.IsCompleted(); i++)
        {
            if (opponent.PostureCtrl.IsPostureChanging)
                opponent.PostureCtrl.ChangePosture(PostureType.Ochs);
            yield return null;
        }
        Assert.IsTrue(clash.Status.IsCompleted(), "Timed out waiting for clash resolution");
        clash.GetAwaiter().GetResult();

        Assert.AreEqual(8, player.Hp);
        Assert.IsTrue(action.Disabled);
        Assert.AreEqual(PostureType.Alber, player.PostureCtrl.CurrentPosture);
        Assert.AreEqual(0, next.DamageBuff);
        Assert.IsTrue(next.CanInvalidate);
    }

    [UnityTest]
    public IEnumerator AbortingDuringPostureSelectionCancelsTheWait()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Room");
        yield return null;

        DuelManager duel = DuelManager.Instance;
        PostureController posture = PlayerController.Instance.PostureCtrl;
        posture.SelectPosture();
        UniTask<bool> wait = duel.WaitForPostures().SuppressCancellationThrow();
        Assert.IsFalse(wait.Status.IsCompleted());

        duel.AbortGame("Match stopped.", false);
        for (int i = 0; i < 60 && !wait.Status.IsCompleted(); i++)
            yield return null;

        Assert.IsTrue(wait.Status.IsCompleted(), "Timed out waiting for cancellation");
        Assert.IsTrue(wait.GetAwaiter().GetResult());
        Assert.IsFalse(posture.IsPostureChanging);
        Assert.IsTrue(duel.HasGameEnded);
        Assert.AreEqual(Phase.GameOver, PhaseManager.CurrentPhase);
    }

    [UnityTest]
    public IEnumerator ThreeClashesWithDupliarenReturnTheOriginalCardsToDust()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Room");
        yield return null;

        PlayerController player = PlayerController.Instance;
        OpponentController opponent = OpponentController.Instance;
        var deck = new System.Collections.Generic.List<CardData>(AssetDatabase.Instance.CardsData);
        deck.RemoveAll(data => data.ThisCardCode == CardData.CardCode.OchsAttack);
        deck = deck.GetRange(0, 8);
        CardData.CardCode[] codes = { CardData.CardCode.Johnhoot, CardData.CardCode.Dupliaren, CardData.CardCode.Jonhau };
        foreach (var code in codes)
            deck.Add(System.Array.Find(AssetDatabase.Instance.CardsData, data => data.ThisCardCode == code));

        Object.FindObjectOfType<DeckZoneController>().SetDeck(deck);
        PhaseManager.CurrentPhase = Phase.Opening;
        for (int i = 0; i < 60 && PhaseManager.CurrentPhase == Phase.Opening; i++)
        {
            if (player.PostureCtrl.IsPostureChanging) player.PostureCtrl.ChangePosture(PostureType.VomTag);
            if (opponent.PostureCtrl.IsPostureChanging) opponent.PostureCtrl.ChangePosture(PostureType.VomTag);
            yield return null;
        }

        Assert.AreEqual(Phase.StrategyPlan, PhaseManager.CurrentPhase);
        DuelManager.SetPlayerActionToken(player.SelfUserType);
        RoomCard[] hand = HandManager.Instance.GetComponentsInChildren<RoomCard>();
        Assert.AreEqual(5, hand.Length);
        for (int i = 0; i < 3; i++)
        {
            PlaceCard(player, hand[i].CardData.ThisCardCode, i);
            ObjectPool.ReturnObject(HandManager.handPoolName, hand[i].gameObject);
        }

        PlanCommitment plan = new(1, new[] { CardData.CardCode.Haeng, CardData.CardCode.Krumphau, CardData.CardCode.Krumphau });
        opponent.PlacePlanCards(plan.Hashes);
        Assert.IsTrue(player.SendPlanCards());
        Assert.IsFalse(player.SendPlanCards());

        for (int i = 0; i < 120 && PhaseManager.TurnCount == 1; i++)
        {
            if (PhaseManager.CurrentPhase == Phase.Duel)
            {
                int slot = DuelManager.StrategyPlanOrder;
                if (player.PlanCardController.IsSelecting)
                    player.PlanCardController.Deploy(slot == 0 ? CardDeployment.Turned : CardDeployment.Opened);
                if (player.PostureCtrl.IsPostureChanging)
                    player.PostureCtrl.ChangePosture(PostureType.VomTag);
                if (DuelManager.ActionToken == opponent.SelfUserType &&
                    opponent.CurrentCard.CurrentDeployment == CardDeployment.Placed)
                    opponent.ApplyDeployment(plan.CreatePlay(slot, CardDeployment.Opened, false));
            }
            yield return null;
        }

        Assert.AreEqual(2, PhaseManager.TurnCount);
        Assert.AreEqual(Phase.StrategyPlan, PhaseManager.CurrentPhase);
        Assert.AreEqual(0, DuelManager.StrategyPlanOrder);
        Assert.AreEqual(6, opponent.Hp);
        Assert.IsNull(player.CurrentCard);
        Assert.IsNull(opponent.CurrentCard);
        Assert.IsFalse(player.IsReadyPlanCard);
        Assert.IsFalse(opponent.IsReadyPlanCard);
        Assert.AreEqual(5, HandManager.Instance.GetComponentsInChildren<RoomCard>().Length);
        CardData[] dust = Object.FindObjectOfType<DustZoneController>().CardsInDust;
        Assert.AreEqual(3, dust.Length);
        Assert.AreEqual(CardData.CardCode.Dupliaren, dust[1].ThisCardCode);
    }

    [UnityTest]
    public IEnumerator TimeoutStopsTheDuelWithoutAwardingAWin()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Room");
        yield return null;

        DuelManager duel = DuelManager.Instance;
        results = 0;
        duel.OnWin.AddListener(() => results++);
        duel.OnLose.AddListener(() => results++);
        UniTask<bool> wait = duel.WaitFor(() => false).SuppressCancellationThrow();
        Object.FindObjectOfType<Room.UI.Timer>().StartTimer(0f);
        for (int i = 0; i < 60 && !wait.Status.IsCompleted(); i++)
            yield return null;

        Assert.IsTrue(wait.Status.IsCompleted());
        Assert.IsTrue(wait.GetAwaiter().GetResult());
        Assert.AreEqual(0, results);
        Assert.AreEqual(Phase.GameOver, PhaseManager.CurrentPhase);
    }

    [UnityTest]
    public IEnumerator RoomListKeepsUnchangedRoomsAndFiltersByName()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Room");
        yield return null;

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
}
