using Card;
using Card.Posture;
using NUnit.Framework;
using Room;
using System;
using UnityEngine;

public class DuelProtocolTests
{
    private static string Message<T>(int sequence, T content, int turn = 1, int slot = 0)
    {
        return JsonUtility.ToJson(new RaiseEventData<T>
        {
            sequence = sequence,
            turn = turn,
            slot = slot,
            content = content
        });
    }

    [Test]
    public void EarlyEventsAreConsumedInOrderAndEachRevealMatchesItsSlot()
    {
        var receiver = new RaiseEventHelper();
        var plan = new PlanCommitment(1, new[] { CardData.CardCode.Rangote, CardData.CardCode.Dupliaren, CardData.CardCode.Jonhau });
        CardPlay play = plan.CreatePlay(1, CardDeployment.Opened, true);
        int[] state = { 10, 8, (int)PostureType.VomTag, (int)PostureType.Pflug };

        Assert.IsTrue(receiver.Enqueue(DuelEventCode.ConfirmPlan, Message(1, plan.Hashes)));
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SetCardDeployment, Message(2, play, slot: 1)));
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SendPosture, Message(3, PostureType.Pflug, slot: 1)));
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.ResolvedSlot, Message(4, state, slot: 1)));

        Assert.IsTrue(receiver.TryReceive(DuelEventCode.ConfirmPlan, 1, 0, out string[] hashes));
        Assert.IsTrue(PlanCommitment.IsValid(hashes, 3));
        Assert.IsTrue(receiver.TryReceive(DuelEventCode.SetCardDeployment, 1, 1, out CardPlay received));
        Assert.AreEqual(CardDeployment.Opened, received.deployment);
        Assert.IsTrue(PlanCommitment.Verify(hashes[1], 1, 1, received.proofs[0]));
        Assert.IsTrue(PlanCommitment.Verify(hashes[0], 1, 0, received.proofs[1]));
        Assert.IsTrue(receiver.TryReceive(DuelEventCode.SendPosture, 1, 1, out PostureType posture));
        Assert.AreEqual(PostureType.Pflug, posture);
        Assert.IsTrue(receiver.TryReceive(DuelEventCode.ResolvedSlot, 1, 1, out int[] receivedState));
        CollectionAssert.AreEqual(state, receivedState);
        Assert.IsFalse(receiver.TryReceive(DuelEventCode.ResolvedSlot, 1, 1, out int[] _));
    }

    [Test]
    public void SequenceGapsAreRejectedAndDuplicatesAreAppliedOnlyOnce()
    {
        var receiver = new RaiseEventHelper();
        string first = Message(1, PostureType.Alber);
        string second = Message(2, PostureType.Ochs);

        Assert.IsFalse(receiver.Enqueue(DuelEventCode.SendPosture, second));
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SendPosture, first));
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SendPosture, first));
        Assert.IsTrue(receiver.TryReceive(DuelEventCode.SendPosture, 1, 0, out PostureType posture));
        Assert.AreEqual(PostureType.Alber, posture);
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SendPosture, first));
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SendPosture, second));
        Assert.IsTrue(receiver.TryReceive(DuelEventCode.SendPosture, 1, 0, out posture));
        Assert.AreEqual(PostureType.Ochs, posture);
        Assert.IsFalse(receiver.TryReceive(DuelEventCode.SendPosture, 1, 0, out posture));
    }

    [TestCase(DuelEventCode.SetActionToken, 1, 0)]
    [TestCase(DuelEventCode.SendPosture, 2, 0)]
    [TestCase(DuelEventCode.SendPosture, 1, 1)]
    public void UnexpectedEventTurnOrSlotCannotChangePosture(DuelEventCode code, int turn, int slot)
    {
        var receiver = new RaiseEventHelper();
        Assert.IsTrue(receiver.Enqueue(code, Message(1, PostureType.Ochs, turn, slot)));
        Assert.Throws<InvalidOperationException>(() =>
            receiver.TryReceive(DuelEventCode.SendPosture, 1, 0, out PostureType _));
    }

    [TestCase(CardDeployment.Turned)]
    [TestCase(CardDeployment.Disabled)]
    public void FaceDownDeploymentCarriesNoValidReveal(CardDeployment deployment)
    {
        var receiver = new RaiseEventHelper();
        var plan = new PlanCommitment(1, new[] { CardData.CardCode.Jonhau });
        string json = Message(1, plan.CreatePlay(0, deployment, false));
        StringAssert.DoesNotContain("\"code\"", json);
        StringAssert.DoesNotContain("\"salt\"", json);
        Assert.IsTrue(receiver.Enqueue(DuelEventCode.SetCardDeployment, json));
        Assert.IsTrue(receiver.TryReceive(DuelEventCode.SetCardDeployment, 1, 0, out CardPlay play));
        Assert.AreEqual(deployment, play.deployment);
        Assert.IsEmpty(play.proofs);
    }

    [Test]
    public void FailedCopyKeepsThePreviousCardHidden()
    {
        var plan = new PlanCommitment(1, new[] { CardData.CardCode.Jonhau, CardData.CardCode.Dupliaren });
        CardPlay play = plan.CreatePlay(1, CardDeployment.Opened, false);
        Assert.AreEqual(1, play.proofs.Length);
        StringAssert.DoesNotContain(plan.Reveal(0).salt, Message(1, play, slot: 1));
    }
}
