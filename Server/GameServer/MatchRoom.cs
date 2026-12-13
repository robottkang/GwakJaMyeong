using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Swordcraft.Server;

internal sealed class MatchRoom(string name)
{
    private sealed class ServerRandom : Random
    {
        public override int Next(int maxValue) => RandomNumberGenerator.GetInt32(maxValue);
    }

    private sealed class Seat(string profile)
    {
        public string Profile => profile;
        public string[]? Deck;
        public int Request;
        public long Deadline;
    }

    private readonly List<Seat> seats = [];
    private string id = "";
    private DuelEngine? duel;
    private string? endReason;
    private long? paused;
    private long grace = 60_000;
    private long finishedAt;

    public string Name => name;
    public int Players => seats.Count;
    public bool Started => duel != null;
    public bool Finished => endReason != null;
    public bool Paused => paused.HasValue;
    public IEnumerable<string> Members => seats.Select(s => s.Profile);

    public void Join(string profile)
    {
        if (Started || Players == 2) throw new RequestError(409, "입장할 수 없는 방입니다.");
        seats.Add(new Seat(profile));
        id = Guid.NewGuid().ToString("N");
    }

    public void Remove(string profile)
    {
        if (Started) return;
        seats.RemoveAll(s => s.Profile == profile);
        foreach (var seat in seats) seat.Deck = null;
        id = Guid.NewGuid().ToString("N");
    }

    public void SetReady(string profile, ClientMessage message, CardDefinition[] cards, long now)
    {
        if (Started || Players != 2 || message.matchId != id)
            throw new RequestError(409, "대기 중인 상대를 확인하세요.");

        var seat = seats.Single(s => s.Profile == profile);
        if (message.ready && !DeckValidator.IsValid(message.deck))
            throw new RequestError(400, "덱 구성을 확인하세요.");

        seat.Deck = message.ready ? message.deck : null;
        if (seats.All(s => s.Deck != null))
        {
            duel = new DuelEngine(cards, seats[0].Deck!, seats[1].Deck!, new ServerRandom());
            UpdateTimers(now);
        }
    }

    public void Play(string profile, ClientMessage message, long now)
    {
        if (duel == null || Finished || Paused || message.matchId != id ||
            !duel.TryApply(Index(profile) + 1, message.command))
            throw new RequestError(409, "허용되지 않는 행동입니다. 현재 단계를 확인하세요.");

        UpdateTimers(now);
    }

    private int Index(string profile) => seats.FindIndex(s => s.Profile == profile);

    private void UpdateTimers(long now)
    {
        // 동시 구상 중 상대가 먼저 확정해도 기존 선택의 마감 시간은 그대로 둔다.
        for (int i = 0; i < seats.Count; i++)
        {
            int request = duel!.View(i + 1).requestId;
            if (request != 0 && seats[i].Request != request)
                seats[i].Deadline = now + 60_000;
            seats[i].Request = request;
        }
    }

    public void Pause(long now) => paused ??= now;

    public void Resume(long now)
    {
        if (paused == null) return;
        long elapsed = now - paused.Value;
        foreach (var seat in seats) seat.Deadline += elapsed;
        grace -= elapsed;
        paused = null;
    }

    private long Remaining(long now)
    {
        if (paused != null) return grace - (now - paused.Value);
        return seats.Where(s => s.Request != 0).Select(s => s.Deadline - now).DefaultIfEmpty(0).Min();
    }

    public bool Expired(long now) => Started && !Finished && Remaining(now) <= 0;
    public bool Forget(long now) => Finished && now - finishedAt >= 60_000;

    public void Finish(GameDatabase db, long now, string reason)
    {
        if (duel == null || Finished) return;
        if (duel.View(1).phase != "GameOver") duel.Abort();
        paused = null;
        finishedAt = now;
        endReason = reason;
        try
        {
            db.Record(id, seats[0].Profile, seats[1].Profile, duel.View(1).winner, reason);
        }
        catch (SqliteException)
        {
            Console.Error.WriteLine("대전 기록을 저장할 수 없습니다.");
            endReason += " 기록 저장 실패";
        }
    }

    public bool Completed => duel?.View(1).phase == "GameOver";

    public ServerMessage View(string profile, long now)
    {
        int index = Index(profile);
        return new ServerMessage
        {
            type = !Started ? "Room" : Finished ? "End" : "State",
            room = name,
            players = Players,
            seat = index + 1,
            matchId = id,
            ready = seats[index].Deck != null,
            opponentReady = Players == 2 && seats[1 - index].Deck != null,
            disconnected = Paused,
            seconds = !Started || Finished ? 0 : (int)Math.Max(0, (Remaining(now) + 999) / 1000),
            message = endReason ?? "",
            state = duel?.View(index + 1)
        };
    }
}
