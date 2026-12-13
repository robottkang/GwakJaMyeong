using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DuelEventHeader
{
    public int turn;
    public int slot;
    public int sequence;
}

[Serializable]
public class RaiseEventData<T> : DuelEventHeader
{
    public T content;
}

public class RaiseEventHelper
{
    private int sentCount = 0;
    private int receivedCount = 0;
    private readonly Queue<(DuelEventCode code, string json)> pending = new();

    public bool RaiseDuelEvent<T>(DuelEventCode code, int turn, int slot, T content)
    {
        var data = new RaiseEventData<T>
        {
            turn = turn,
            slot = slot,
            sequence = sentCount + 1,
            content = content
        };
        if (!PhotonNetwork.RaiseEvent((byte)code, JsonUtility.ToJson(data),
            RaiseEventOptions.Default, SendOptions.SendReliable)) return false;

        sentCount++;
        return true;
    }

    // Photon은 같은 채널의 이벤트를 순서대로 전달하지만, 로컬 페이즈보다 먼저 도착할 수 있다.
    public bool Enqueue(DuelEventCode code, string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > 4096) return false;

        var header = JsonUtility.FromJson<DuelEventHeader>(json);
        if (header == null || header.sequence <= 0) return false;
        if (header.sequence <= receivedCount) return true;
        if (header.sequence != receivedCount + 1 || pending.Count >= 16) return false;

        pending.Enqueue((code, json));
        receivedCount++;
        return true;
    }

    public bool TryReceive<T>(DuelEventCode code, int turn, int slot, out T content)
    {
        content = default;
        if (pending.Count == 0) return false;

        var message = pending.Dequeue();
        var data = JsonUtility.FromJson<RaiseEventData<T>>(message.json);
        if (message.code != code || data == null || data.turn != turn || data.slot != slot)
            throw new InvalidOperationException("Unexpected duel event, turn or slot.");

        content = data.content;
        return true;
    }
}
