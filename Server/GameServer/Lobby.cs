namespace Swordcraft.Server;

internal sealed class Lobby(GameDatabase db, CardDefinition[] cards, TimeProvider clock, ProfileSessions sessions) : BackgroundService
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, Client> online = new();
    private readonly Dictionary<string, MatchRoom> rooms = new();
    private readonly Dictionary<string, MatchRoom> membership = new();
    private bool stopping;

    public long Now => (long)clock.GetElapsedTime(0).TotalMilliseconds;

    public bool Connect(Client client)
    {
        lock (gate)
        {
            if (stopping || !online.TryAdd(client.Profile, client)) return false;
            long now = Now;
            client.Accept(now);
            if (membership.TryGetValue(client.Profile, out var room))
            {
                if (Expire(room, now)) return true;
                if (room.Members.All(online.ContainsKey)) room.Resume(now);
                Broadcast(room, now);
            }
            else client.Send(Rooms());

            return true;
        }
    }

    public void Disconnect(Client client)
    {
        lock (gate)
        {
            if (!online.Remove(client.Profile) || !membership.TryGetValue(client.Profile, out var room))
                return;

            long now = Now;
            if (!room.Started) Leave(client.Profile, room, now);
            else if (!room.Finished && !Expire(room, now))
            {
                room.Pause(now);
                Broadcast(room, now);
            }
        }
    }

    public void Receive(Client client, ClientMessage input)
    {
        if (!sessions.Valid(client.Digest))
        {
            client.Finish();
            return;
        }
        if (input.type == "Ping")
        {
            client.Send(new ServerMessage { type = "Pong" });
            return;
        }

        // 게임 상태를 바꿀 수 있는 경로는 하나로 모으고 소켓 쓰기는 각 연결의 큐에 맡긴다.
        lock (gate)
        {
            if (stopping) return;
            string profile = client.Profile;
            long now = Now;
            membership.TryGetValue(profile, out var room);
            try
            {
                if (room != null && input.type != "Leave" && Expire(room, now)) return;

                switch (input.type)
                {
                    case "List" when room == null:
                        client.Send(Rooms());
                        break;
                    case "Create" when room == null:
                    case "Join" when room == null:
                        string name = Wire.Name(input.room);
                        if (input.type == "Create" && !rooms.TryAdd(name, new MatchRoom(name)))
                            throw new RequestError(409, "같은 이름의 방이 있습니다.");
                        if (!rooms.TryGetValue(name, out var destination))
                            throw new RequestError(404, "방을 찾을 수 없습니다.");

                        destination.Join(profile);
                        membership.Add(profile, destination);
                        Broadcast(destination, now);
                        UpdateLobby();
                        break;
                    case "Ready" when room != null:
                        room.SetReady(profile, input, cards, now);
                        Broadcast(room, now);
                        if (room.Started) UpdateLobby();
                        break;
                    case "Play" when room != null:
                        room.Play(profile, input, now);
                        if (room.Completed)
                        {
                            room.Finish(db, now, "대전 종료");
                            UpdateLobby();
                        }
                        Broadcast(room, now);
                        break;
                    case "Leave":
                        client.Send(new ServerMessage { type = "Left" });
                        if (room == null) client.Send(Rooms());
                        else Leave(profile, room, now);
                        break;
                    default:
                        client.Error("요청할 수 없는 상태입니다.");
                        break;
                }
            }
            catch (RequestError error)
            {
                client.Error(error.Message);
            }
        }
    }

    private void Leave(string profile, MatchRoom room, long now)
    {
        membership.Remove(profile);
        if (!room.Started) room.Remove(profile);
        else room.Finish(db, now, "상대방이 대전을 떠났습니다.");

        if (!room.Members.Any(member => membership.GetValueOrDefault(member) == room))
            rooms.Remove(room.Name);
        else Broadcast(room, now);

        UpdateLobby();
    }

    private void Broadcast(MatchRoom room, long now)
    {
        foreach (string member in room.Members)
            if (membership.GetValueOrDefault(member) == room && online.TryGetValue(member, out var client))
                client.Send(room.View(member, now));
    }

    private ServerMessage Rooms()
    {
        return new ServerMessage
        {
            type = "Rooms",
            rooms = rooms.Values.Where(r => !r.Finished).Select(r => new RoomInfo
            {
                name = r.Name,
                players = r.Players,
                playing = r.Started
            }).ToArray()
        };
    }

    private void UpdateLobby()
    {
        var list = Rooms();
        foreach (var client in online.Values)
            if (!membership.ContainsKey(client.Profile)) client.Send(list);
    }

    private bool Expire(MatchRoom room, long now)
    {
        if (!room.Expired(now)) return false;
        room.Finish(db, now, room.Paused ? "재접속 제한 시간 초과" : "선택 제한 시간 초과");
        Broadcast(room, now);
        UpdateLobby();
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken)) Tick();
    }

    public void Tick()
    {
        lock (gate)
        {
            long now = Now;
            sessions.Prune();
            foreach (var client in online.Values)
            {
                if (!sessions.Valid(client.Digest)) client.Finish();
                else if (now - client.LastSeen >= 30_000) client.Abort();
            }

            foreach (var room in rooms.Values.ToArray())
            {
                if (!room.Started || Expire(room, now) || !room.Forget(now)) continue;
                foreach (var member in room.Members)
                {
                    if (membership.GetValueOrDefault(member) != room || online.ContainsKey(member)) continue;
                    membership.Remove(member);
                }
                if (!membership.ContainsValue(room)) rooms.Remove(room.Name);
            }
        }
    }

    public void Shutdown()
    {
        lock (gate)
        {
            stopping = true;
            long now = Now;
            foreach (var room in rooms.Values.Where(r => r.Started && !r.Finished))
            {
                room.Finish(db, now, "서버 종료");
                Broadcast(room, now);
            }

            foreach (var client in online.Values) client.Finish();
        }
    }
}
