using Card;
using Card.Posture;
using ExitGames.Client.Photon;
using NUnit.Framework;
using Photon.Pun;
using Photon.Realtime;
using Room;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class DuelRoomTests
{
    private class Peer : Player
    {
        public Peer() : base("Opponent", 2, false) { }
    }

    private Peer peer;
    private int wins;
    private int losses;

    private IEnumerator PlayUntilLethalDamage()
    {
        PhotonNetwork.OfflineMode = true;
        Assert.IsTrue(PhotonNetwork.OfflineMode);
        Assert.IsTrue(PhotonNetwork.CreateRoom("DuelRoomTests"));
        peer = new Peer();
        Assert.IsTrue(PhotonNetwork.CurrentRoom.AddPlayer(peer));

        AsyncOperation loading = SceneManager.LoadSceneAsync("Room");
        while (!loading.isDone) yield return null;
        yield return null;

        Assert.IsTrue(DuelManager.Instance.IsOnline);
        wins = losses = 0;
        DuelManager.Instance.OnWin.AddListener(() => wins++);
        DuelManager.Instance.OnLose.AddListener(() => losses++);

        PlayerController player = PlayerController.Instance;
        OpponentController opponent = OpponentController.Instance;
        DuelManager duel = DuelManager.Instance;
        opponent.ApplyDamage(6);
        DuelManager.SetPlayerActionToken(UserType.Player1);
        PhaseManager.CurrentPhase = Phase.StrategyPlan;
        foreach (StrategyPlan slot in player.StrategyPlans)
        {
            GameObject obj = ObjectPool.GetObject("Card Pool");
            obj.GetComponent<PlanCard>().Initialize(CardData.CardCode.Jonhau, player);
            slot.PlaceCard(obj);
        }
        Assert.IsTrue(player.SendPlanCards());

        PlanCommitment plan = new(1, new[]
        {
            CardData.CardCode.Krumphau, CardData.CardCode.Jonhau, CardData.CardCode.Haeng
        });
        Receive(1, DuelEventCode.ConfirmPlan, plan.Hashes);
        Receive(2, DuelEventCode.SetCardDeployment, plan.CreatePlay(0, CardDeployment.Opened, false));

        for (int i = 0; i < 60 && !duel.HasLethalDamage; i++)
        {
            if (player.PlanCardController.IsSelecting)
                player.PlanCardController.Deploy(CardDeployment.Opened);
            yield return null;
        }

        Assert.IsTrue(duel.HasLethalDamage);
        Assert.AreEqual(0, opponent.Hp);
        Assert.AreEqual(10, player.Hp);
        yield return null;
        Assert.AreEqual(Phase.Duel, PhaseManager.CurrentPhase);
        Assert.AreEqual(0, wins + losses);
    }

    [UnityTearDown]
    public IEnumerator CloseRoom()
    {
        // 테스트 종료 시 OnLeftRoom이 로비를 다시 열지 않도록 한다.
        RoomManager room = Object.FindObjectOfType<RoomManager>();
        if (room != null) room.enabled = false;
        PhotonNetwork.OfflineMode = false;
        yield return new ExitPlayMode();
    }

    private void Receive<T>(int sequence, DuelEventCode code, T content)
    {
        EventData data = new() { Code = (byte)code };
        data.Parameters[ParameterCode.ActorNr] = peer.ActorNumber;
        data.Parameters[ParameterCode.Data] = JsonUtility.ToJson(new RaiseEventData<T>
        {
            sequence = sequence,
            turn = 1,
            slot = 0,
            content = content
        });
        DuelManager.Instance.OnEvent(data);
    }

    private int[] Result(int opponentHp)
    {
        // 공개된 첫 번째 카드 외의 두 슬롯은 양쪽 모두 카드 코드가 -1이다.
        return new[]
        {
            (int)UserType.Player1,
            10, (int)PostureType.VomTag,
            (int)CardDeployment.Opened, (int)CardData.CardCode.Jonhau, 0, 0, 1, 1, 0, 0, 0,
            (int)CardDeployment.Placed, -1, 0, 0, 1, 1, 0, 0, 0,
            (int)CardDeployment.Placed, -1, 0, 0, 1, 1, 0, 0, 0,
            opponentHp, (int)PostureType.VomTag,
            (int)CardDeployment.Opened, (int)CardData.CardCode.Krumphau, 0, 0, 1, 1, 0, 0, 0,
            (int)CardDeployment.Placed, -1, 0, 0, 1, 1, 0, 0, 0,
            (int)CardDeployment.Placed, -1, 0, 0, 1, 1, 0, 0, 0
        };
    }

    [UnityTest]
    public IEnumerator MatchingFinalResultAwardsOneWin()
    {
        yield return new EnterPlayMode();
        IEnumerator play = PlayUntilLethalDamage();
        while (play.MoveNext()) yield return null;
        Receive(3, DuelEventCode.ResolvedSlot, Result(0));
        for (int i = 0; i < 60 && !DuelManager.Instance.HasGameEnded; i++)
            yield return null;

        Assert.AreEqual(Phase.GameOver, PhaseManager.CurrentPhase);
        Receive(3, DuelEventCode.ResolvedSlot, Result(0));
        Assert.AreEqual(1, wins);
        Assert.AreEqual(0, losses);
    }

    [UnityTest]
    public IEnumerator MismatchedFinalHpStopsWithoutAwardingAWin()
    {
        yield return new EnterPlayMode();
        IEnumerator play = PlayUntilLethalDamage();
        while (play.MoveNext()) yield return null;
        Receive(3, DuelEventCode.ResolvedSlot, Result(1));
        for (int i = 0; i < 60 && !DuelManager.Instance.HasGameEnded; i++)
            yield return null;

        Assert.AreEqual(Phase.GameOver, PhaseManager.CurrentPhase);
        Assert.AreEqual(0, wins + losses);
    }

    [UnityTest]
    public IEnumerator PeerLeavingBeforeConfirmationCancelsThePendingResult()
    {
        yield return new EnterPlayMode();
        IEnumerator play = PlayUntilLethalDamage();
        while (play.MoveNext()) yield return null;
        Object.FindObjectOfType<RoomManager>().OnPlayerLeftRoom(peer);
        Receive(3, DuelEventCode.ResolvedSlot, Result(0));
        yield return null;

        Assert.AreEqual(Phase.GameOver, PhaseManager.CurrentPhase);
        Assert.AreEqual(0, wins + losses);
    }
}
