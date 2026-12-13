using Card;
using NUnit.Framework;
using Room;
using System;
using UnityEngine;

public class PlanCommitmentTests
{
    private static PlanCommitment CreatePlan()
    {
        return new PlanCommitment(1, new[] { CardData.CardCode.Jonhau, CardData.CardCode.Jonhau, CardData.CardCode.Rangote });
    }

    [Test]
    public void PlanOnlySendsHashesBeforeReveal()
    {
        PlanCommitment plan = CreatePlan();
        string json = JsonUtility.ToJson(new RaiseEventData<string[]> { turn = 1, slot = 0, sequence = 1, content = plan.Hashes });
        string[] hashes = JsonUtility.FromJson<RaiseEventData<string[]>>(json).content;

        Assert.IsTrue(PlanCommitment.IsValid(hashes, 3));
        StringAssert.DoesNotContain("\"code\"", json);
        StringAssert.DoesNotContain("\"salt\"", json);
        for (int i = 0; i < hashes.Length; i++)
        {
            CardProof proof = plan.Reveal(i);
            StringAssert.DoesNotContain(proof.salt, json);
            CardProof received = JsonUtility.FromJson<CardProof>(JsonUtility.ToJson(proof));
            Assert.IsTrue(PlanCommitment.Verify(hashes[i], 1, i, received));
        }
    }

    [Test]
    public void RepeatedCardsUseIndependentSalts()
    {
        PlanCommitment plan = CreatePlan();
        CardProof first = plan.Reveal(0);
        Assert.AreNotEqual(first.salt, plan.Reveal(1).salt);
        Assert.AreNotEqual(first.salt, CreatePlan().Reveal(0).salt);
        Assert.GreaterOrEqual(Convert.FromBase64String(first.salt).Length, 16);
    }

    [Test]
    public void RevealRejectsWrongTurnSlotCodeOrSalt()
    {
        PlanCommitment plan = CreatePlan();
        string hash = plan.Hashes[0];
        CardProof proof = plan.Reveal(0);
        Assert.IsFalse(PlanCommitment.Verify(hash, 2, 0, proof));
        Assert.IsFalse(PlanCommitment.Verify(hash, 1, 1, proof));
        Assert.IsFalse(PlanCommitment.Verify(hash, 1, 0, plan.Reveal(1)));
        proof.code = CardData.CardCode.Rangote;
        Assert.IsFalse(PlanCommitment.Verify(hash, 1, 0, proof));
        Assert.IsTrue(PlanCommitment.Verify(hash, 1, 0, plan.Reveal(0)));
    }

    [TestCase(CardData.CardCode.OchsAttack)]
    [TestCase((CardData.CardCode)999)]
    public void InvalidCardsCannotBeCommittedOrRevealed(CardData.CardCode code)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlanCommitment(1, new[] { code }));
        PlanCommitment plan = CreatePlan();
        CardProof proof = plan.Reveal(0);
        proof.code = code;
        Assert.IsFalse(PlanCommitment.Verify(plan.Hashes[0], 1, 0, proof));
    }

    [Test]
    public void MalformedPlanOrProofIsRejected()
    {
        PlanCommitment plan = CreatePlan();
        string[] hashes = plan.Hashes;
        Assert.IsFalse(PlanCommitment.IsValid(null, 3));
        Assert.IsFalse(PlanCommitment.IsValid(hashes, 2));
        hashes[1] = new string('!', 44);
        Assert.IsFalse(PlanCommitment.IsValid(hashes, 3));
        Assert.IsTrue(PlanCommitment.IsValid(plan.Hashes, 3));
        Assert.IsFalse(PlanCommitment.Verify(hashes[0], 1, 0, null));
        CardProof proof = plan.Reveal(0);
        proof.salt = null;
        Assert.IsFalse(PlanCommitment.Verify(hashes[0], 1, 0, proof));
    }
}
