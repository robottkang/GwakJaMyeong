using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Swordcraft;
using Swordcraft.Server;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class Program
{
    private sealed class Clock : TimeProvider
    {
        private long time;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Interlocked.Read(ref time);
        public void Advance(int seconds) => Interlocked.Add(ref time, seconds * 1000);
    }

    private static readonly CardDefinition[] cards = Wire.LoadCards();
    private static readonly Clock clock = new();
    private static readonly string[] deck = DeckValidator.StarterDeck;
    private static readonly string key = NewKey();
    private static string NewKey() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    public static async Task Main()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, $"test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "test.sqlite");
        try
        {
            string id;
            await using (var first = GameHost.Create(path, cards, 0, proxyHost: "service.invalid"))
            {
                await first.StartAsync();
                id = await TestDecks(first.Urls.Single());
                await first.StopAsync();
            }

            Import(dir, path, id);
            await using var app = GameHost.Create(path, cards, 0, clock);
            await app.StartAsync();
            var host = app.Urls.Single();
            using var profile = await Login(host, key);
            Check((await profile.GetFromJsonAsync<Deck>("/decks/기본"))!.Cards.SequenceEqual(deck));
            Check((await profile.GetFromJsonAsync<Deck>("/decks/이전"))!.Cards.SequenceEqual(deck));
            Pass("restart with imported data");

            await TestAuth(host);
            await TestSessions(host);
            await TestSessionRenewal(host);
            await TestWireLimits(host);
            await TestPausedTimeout(host);
            await TestConcurrentRooms(host);
            await TestBattle(host, path);
            await TestShutdown(app, host);
            using var check = Open(path);
            using var version = check.CreateCommand();
            version.CommandText = "PRAGMA user_version";
            Check((long)version.ExecuteScalar()! == 1);
            version.CommandText = "PRAGMA user_version = 2";
            version.ExecuteNonQuery();
            try
            {
                _ = new GameDatabase(path, cards);
                throw new Exception("Opening a newer schema should fail.");
            }
            catch (InvalidDataException) { }
            version.CommandText = "PRAGMA user_version";
            Check((long)version.ExecuteScalar()! == 2);
            Pass("newer SQLite schema refused without downgrade");
        }
        finally
        {
            // 삭제 대상은 이 테스트가 만든 파일로 한정한다.
            foreach (string file in Directory.GetFiles(dir, "*.sqlite"))
                File.Delete(file);
            Directory.Delete(dir);
        }
    }

    private static HttpClient Http(string host, string? token = null)
    {
        var client = new HttpClient { BaseAddress = new Uri(host), Timeout = TimeSpan.FromSeconds(5) };
        if (token != null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    static async Task<HttpClient> Login(string host, string device)
    {
        using var request = Http(host, device);
        using var response = await request.PostAsync("/auth/login", null);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<JsonElement>();
        Check(auth.GetProperty("expiresIn").GetInt32() == 1800);
        return Http(host, auth.GetProperty("token").GetString());
    }

    static async Task TestAuth(string host)
    {
        using var raw = Http(host, key);
        Check((await raw.GetAsync("/decks")).StatusCode == HttpStatusCode.Unauthorized);
        using var a = await Login(host, key);
        using var b = await Login(host, key);
        Check((await a.PostAsync("/auth/logout", null)).StatusCode == HttpStatusCode.NoContent);
        Check((await a.GetAsync("/me")).StatusCode == HttpStatusCode.Unauthorized);
        Check((await b.GetAsync("/me")).IsSuccessStatusCode);
        clock.Advance(1801);
        Check((await b.GetAsync("/decks")).StatusCode == HttpStatusCode.Unauthorized);
        using var renewed = await Login(host, key);
        Check((await renewed.GetAsync("/decks")).IsSuccessStatusCode);
        Pass("device credentials, token expiry, logout and new session");

        using (var connected = await Peer.Session(host, renewed))
        {
            await connected.Read("Rooms");
            using var denied = await renewed.PostAsync("/auth/logout", null);
            Check(denied.IsSuccessStatusCode);
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            var result = await connected.socket.ReceiveAsync(new byte[1024], timeout.Token);
            Check(result.MessageType == WebSocketMessageType.Close);
        }
        Pass("revoked session closes the active WebSocket");
    }

    static async Task<string> TestDecks(string host)
    {
        using var guest = Http(host);
        using var a = await Login(host, key);
        using var b = await Login(host, NewKey());
        var catalogue = await guest.GetFromJsonAsync<JsonElement>("/cards");
        Check(catalogue.GetProperty("cards").GetArrayLength() == 15);
        Check((await guest.GetAsync("/decks")).StatusCode == HttpStatusCode.Unauthorized);
        guest.DefaultRequestHeaders.Add("Origin", "null");
        Check((await guest.GetAsync("/cards")).StatusCode == HttpStatusCode.Forbidden);
        guest.DefaultRequestHeaders.Remove("Origin");
        guest.DefaultRequestHeaders.Host = "invalid";
        Check((await guest.GetAsync("/cards")).StatusCode == HttpStatusCode.Forbidden);
        guest.DefaultRequestHeaders.Host = "service.invalid";
        Check((await guest.GetAsync("/cards")).StatusCode == HttpStatusCode.Forbidden);
        guest.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        Check((await guest.GetAsync("/cards")).IsSuccessStatusCode);
        Pass("catalogue, authentication, HTTPS proxy, host and browser origin");

        string id = (await a.GetFromJsonAsync<JsonElement>("/me")).GetProperty("id").GetString()!;
        const string route = "/decks/한글%20덱";
        Check((await a.PutAsJsonAsync(route, new { cards = deck })).StatusCode == HttpStatusCode.Created);
        Check((await b.GetAsync(route)).StatusCode == HttpStatusCode.NotFound);
        Check((await b.DeleteAsync(route)).StatusCode == HttpStatusCode.NotFound);
        Check((await b.PutAsJsonAsync(route, new { cards = deck.Reverse() })).StatusCode == HttpStatusCode.Created);
        a.DefaultRequestHeaders.IfNoneMatch.Add(EntityTagHeaderValue.Any);
        Check((await a.PutAsJsonAsync(route, new { cards = deck.Reverse() })).StatusCode == HttpStatusCode.Conflict);
        a.DefaultRequestHeaders.IfNoneMatch.Clear();
        Check((await a.PutAsJsonAsync("/decks/copy", new { cards = deck })).StatusCode == HttpStatusCode.Created);
        Check((await a.PostAsJsonAsync(route + "/rename", new { name = "copy" })).StatusCode == HttpStatusCode.Conflict);
        Check((await a.DeleteAsync("/decks/copy")).IsSuccessStatusCode);
        Pass("deck create, owner isolation, conflict handling and delete");

        foreach (var invalid in new[]
        {
            deck.Take(10), deck.Take(10).Append("OchsAttack"), deck.Take(10).Append("unknown"),
            Enumerable.Repeat("Jonhau", 11)
        })
            Check((await a.PutAsJsonAsync(route, new { cards = invalid })).StatusCode == HttpStatusCode.BadRequest);

        Check((await a.PutAsync(route, new StringContent("invalid"))).StatusCode == HttpStatusCode.UnsupportedMediaType);
        Check((await a.PutAsync(route, new StringContent("{", Encoding.UTF8, "application/json"))).StatusCode == HttpStatusCode.BadRequest);
        var oversized = new StringContent(new string(' ', 9000), Encoding.UTF8, "application/json");
        Check((await a.PutAsync(route, oversized)).StatusCode == HttpStatusCode.RequestEntityTooLarge);
        Check((await a.PostAsJsonAsync(route + "/rename", new { name = "기본" })).IsSuccessStatusCode);
        Check((await a.GetFromJsonAsync<Deck>("/decks/기본"))!.Cards.SequenceEqual(deck));
        Pass("invalid deck, JSON and body limits preserve the original");
        return id;
    }

    static void Import(string dir, string path, string owner)
    {
        string source = Path.Combine(dir, "legacy.sqlite");
        using (var db = Open(source))
        {
            using var create = db.CreateCommand();
            create.CommandText = """
                CREATE TABLE decks(name TEXT PRIMARY KEY);
                CREATE TABLE deck_cards(deck TEXT, slot INTEGER, code TEXT);
                INSERT INTO decks VALUES ('이전');
                INSERT INTO deck_cards SELECT '이전', key, value FROM json_each($cards);
                """;
            create.Parameters.AddWithValue("$cards", JsonSerializer.Serialize(deck));
            create.ExecuteNonQuery();
        }

        byte[] before = File.ReadAllBytes(source);
        var store = new GameDatabase(path, cards);
        Check(store.ImportLegacy(source, owner) == 1);
        Check(Directory.GetFiles(dir, "legacy-*.sqlite").Length == 1);
        Check(File.ReadAllBytes(source).SequenceEqual(before));
        using (var db = Open(source))
        {
            using var insert = db.CreateCommand();
            insert.CommandText = """
                INSERT INTO decks VALUES ('가');
                INSERT INTO deck_cards SELECT '가', slot, code FROM deck_cards WHERE deck='이전';
                """;
            insert.ExecuteNonQuery();
        }
        try
        {
            store.ImportLegacy(source, owner);
            throw new Exception("Expected import collision.");
        }
        catch (RequestError e) when (e.Status == 409) { }
        Check(!store.List(owner).Any(d => d.Name == "가"));
        Pass("legacy backup, source integrity, atomic collision rollback");
    }

    private static SqliteConnection Open(string path)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        db.Open();
        return db;
    }

    private static async Task TestSessions(string host)
    {
        using var one = await Peer.JoinLobby(host, key);
        using var two = await Peer.JoinLobby(host);
        using var three = await Peer.JoinLobby(host);
        using var duplicate = await Peer.Connect(host, key);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        var result = await duplicate.socket.ReceiveAsync(new byte[1024], timeout.Token);
        Check(result.CloseStatus == WebSocketCloseStatus.PolicyViolation);
        await one.Send(new() { type = "Create", room = "대전" });
        Check((await one.Read("Room")).players == 1);
        Check((await two.Read("Rooms")).rooms.Any(room => room.name == "대전"));
        await two.Send(new() { type = "Join", room = "대전" });
        var pair = await one.Read("Room");
        await two.Read("Room");
        await three.Send(new() { type = "Join", room = "대전" });
        await three.Read("Error");
        await one.Ready(pair.matchId);
        Check((await one.Read("Room")).ready);
        Check((await two.Read("Room")).opponentReady);
        await two.Send(new() { type = "Leave" });
        await two.Read("Left");
        var single = await one.Read("Room");
        Check(!single.ready && single.players == 1);
        await three.Send(new() { type = "Join", room = "대전" });
        var next = await one.Read("Room");
        await three.Read("Room");
        await one.Ready(pair.matchId);
        await one.Read("Error");
        await one.Ready(next.matchId);
        await three.Ready(next.matchId);
        var start = await one.Read("State");
        await three.Read("State");
        Check(start.matchId != pair.matchId);
        Pass("duplicate login, two seats, replacement resets readiness, stale ready rejection");

        three.Dispose();
        var paused = await one.Read("State");
        Check(paused.disconnected && paused.state.revision == start.state.revision);
        clock.Advance(5);
        using var reconnect = await Peer.Connect(host, three.Key);
        var resumed = await reconnect.Read("State");
        Check(!resumed.disconnected && resumed.seat == 2 && resumed.matchId == start.matchId);
        Check((await one.Read("State")).state.hand.SequenceEqual(start.state.hand));
        await reconnect.Send(new() { type = "Leave" });
        await reconnect.Read("Left");
        Check((await one.Read("End")).state.winner == 0);
        Pass("pause, reconnect snapshot, explicit leave cancels match");

        await reconnect.Send(new() { type = "Create", room = "대전" });
        var replacement = await reconnect.Read("Room");
        Check(replacement.players == 1 && replacement.matchId != start.matchId);
        await one.Send(new() { type = "Leave" });
        await one.Read("Left");
        Check((await one.Read("Rooms")).rooms.Any(r => r.name == "대전" && r.players == 1));
        await one.Send(new() { type = "Join", room = "대전" });
        Check((await reconnect.Read("Room")).players == 2);
        Pass("abandoned room name is reusable while the other seat is viewing the result");
    }

    static async Task TestSessionRenewal(string host)
    {
        string first = NewKey(), second = NewKey();
        using var authA = await Login(host, first);
        using var authB = await Login(host, second);
        clock.Advance(1786);
        using var a = await Peer.Session(host, authA);
        using var b = await Peer.Session(host, authB);
        await a.Read("Rooms");
        await b.Read("Rooms");
        var before = await Start(a, b, "세션갱신");
        clock.Advance(14);
        await Task.WhenAll(a.Send(new() { type = "Ping" }), b.Send(new() { type = "Ping" }));

        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        async Task WaitForClose(Peer peer)
        {
            byte[] buffer = new byte[65536];
            while (true)
            {
                var frame = await peer.socket.ReceiveAsync(buffer, timeout.Token);
                if (frame.MessageType != WebSocketMessageType.Close) continue;
                Check(frame.CloseStatus == WebSocketCloseStatus.EndpointUnavailable);
                return;
            }
        }
        await Task.WhenAll(WaitForClose(a), WaitForClose(b));

        // 이전 소켓의 종료 응답보다 새 로그인이 먼저 도착해도 새 연결은 유지돼야 한다.
        clock.Advance(2);
        using var nextA = await Peer.Connect(host, first);
        var paused = await nextA.Read("State");
        Check(paused.disconnected && paused.seconds == 58);
        using var nextB = await Peer.Connect(host, second);
        var viewA = await nextA.Read("State");
        var viewB = await nextB.Read("State");
        Check(!viewA.disconnected && !viewB.disconnected && viewA.seconds == 46 && viewB.seconds == 46);
        Check(viewA.matchId == before[0].matchId && viewB.matchId == before[1].matchId);
        Check(viewA.state.hand.SequenceEqual(before[0].state.hand) && viewB.state.hand.SequenceEqual(before[1].state.hand));
        await Task.WhenAll(a.socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", timeout.Token),
            b.socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", timeout.Token));
        var actor = viewA.state.requestId != 0 ? nextA : nextB;
        var state = actor == nextA ? viewA.state : viewB.state;
        await actor.Send(new()
        {
            type = "Play", matchId = viewA.matchId,
            command = new() { type = "Posture", posture = 1, requestId = state.requestId }
        });
        Check((await nextA.Read("State")).state.revision > state.revision);
        Check((await nextB.Read("State")).state.revision > state.revision);
        Pass("both expired sessions close gracefully and renew before delayed close acknowledgements");
    }

    static async Task TestWireLimits(string host)
    {
        using var bad = await Peer.JoinLobby(host);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        await bad.socket.SendAsync("{"u8.ToArray(), WebSocketMessageType.Text, true, timeout.Token);
        await bad.Read("Error");
        await bad.socket.SendAsync(new byte[8193], WebSocketMessageType.Text, true, timeout.Token);
        var close = await bad.socket.ReceiveAsync(new byte[1024], timeout.Token);
        Check(close.CloseStatus == WebSocketCloseStatus.MessageTooBig);
        Pass("WebSocket JSON validation and frame limit");
    }

    static async Task TestPausedTimeout(string host)
    {
        using var a = await Peer.JoinLobby(host);
        using var b = await Peer.JoinLobby(host);
        await Start(a, b, "대기");
        a.Dispose();
        Check((await b.Read("State")).disconnected);
        for (int i = 0; i < 3; ++i)
        {
            clock.Advance(21);
            await b.Send(new() { type = "Ping" });
            await b.Read("Pong");
        }
        var end = await b.Read("End");
        Check(end.state.winner == 0 && end.message.Contains("재접속"));
        Pass("reconnect deadline expires without awarding victory");
    }

    static async Task TestConcurrentRooms(string host)
    {
        using var a = await Peer.JoinLobby(host);
        using var b = await Peer.JoinLobby(host);
        using var c = await Peer.JoinLobby(host);
        using var d = await Peer.JoinLobby(host);
        await Start(a, b, "A");
        var cd = await Start(c, d, "B");
        await a.Send(new() { type = "Play", matchId = cd[0].matchId, command = new() { type = "Posture", posture = 1 } });
        await a.Read("Error");
        await a.Send(new() { type = "Leave" });
        await b.Read("End");
        int seat = cd[0].state.requestId > 0 ? 0 : 1;
        var peer = seat == 0 ? c : d;
        var play = new ClientMessage
        {
            type = "Play", matchId = cd[seat].matchId,
            command = new() { type = "Posture", posture = 1, requestId = cd[seat].state.requestId }
        };
        await peer.Send(play);
        Check((await c.Read("State")).state.revision > cd[0].state.revision);
        await d.Read("State");
        await peer.Send(play);
        await peer.Read("Error");
        Pass("parallel matches, stale play and duplicate command isolation");

        for (int i = 0; i < 3; ++i)
        {
            clock.Advance(21);
            foreach (Peer player in new[] { c, d })
            {
                await player.Send(new() { type = "Ping" });
                await player.Read("Pong");
            }
        }
        var end = await c.Read("End");
        Check(end.state.winner == 0 && (await d.Read("End")).state.winner == 0);
        Pass("authoritative time limit cancels an idle match");

        await d.Send(new() { type = "Leave" });
        await d.Read("Left");
        await c.Send(new() { type = "Ping" });
        await c.Read("Pong");
        await d.Send(new() { type = "Create", room = "B" });
        var fresh = await d.Read("Room");
        Check(fresh.matchId != end.matchId);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        await c.socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", timeout.Token);
        using var oldSeat = await Peer.Connect(host, c.Key);
        var restored = await oldSeat.Read("End");
        Check(restored.matchId == end.matchId && restored.message == end.message && restored.seat == end.seat);
        await oldSeat.Send(new() { type = "Leave" });
        await oldSeat.Read("Left");
        var list = await oldSeat.Read("Rooms");
        Check(list.rooms.Any(r => r.name == "B" && r.players == 1));
        await oldSeat.Send(new() { type = "Join", room = "B" });
        Check((await d.Read("Room")).players == 2);
        Pass("timeout sends one End, preserves the old result and isolates the replacement room");
    }

    static async Task TestBattle(string host, string path)
    {
        using var a = await Peer.JoinLobby(host);
        using var b = await Peer.JoinLobby(host);
        var first = new BotPlayerAgent(cards, 1, 11);
        var second = new BotPlayerAgent(cards, 1, 22);
        var views = await Start(a, b, "모의대전");
        bool hidden = false;
        for (int i = 0; i < 1000; i++)
        {
            clock.Advance(1);
            int seat = views[0].state.requestId > 0 ? 0 : 1;
            var view = views[seat];
            var action = (seat == 0 ? first : second).Choose(view.state);
            await (seat == 0 ? a : b).Send(new() { type = "Play", matchId = view.matchId, command = action });
            views = [await a.Read("State", "End"), await b.Read("State", "End")];
            Check(views[0].state.revision == views[1].state.revision);
            Check(views[0].state.self.hp == views[1].state.opponent.hp);
            if (views[1].state.request == "Plan" && views[1].state.opponent.confirmed)
            {
                Check(views[1].state.opponent.originals.All(string.IsNullOrEmpty));
                Check(views[1].state.opponent.plans.All(string.IsNullOrEmpty));
                hidden = true;
            }
            if (views[0].type == "End") break;
        }
        Check(hidden && views[0].type == "End" && views[1].type == "End");
        Check(views[0].state.winner is 1 or 2 && views[0].state.winner == views[1].state.winner);
        using var db = Open(path);
        using var query = db.CreateCommand();
        query.CommandText = "SELECT winner FROM results WHERE id=$id";
        query.Parameters.AddWithValue("$id", views[0].matchId);
        Check((long)query.ExecuteScalar()! == views[0].state.winner);
        Pass("two clients through victory, private hands, public results and SQLite record");

        using var next = await Peer.JoinLobby(host);
        await next.Send(new() { type = "Create", room = "모의대전" });
        Check((await next.Read("Room")).matchId != views[0].matchId);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        await a.socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", timeout.Token);
        using var restored = await Peer.Connect(host, a.Key);
        var final = await restored.Read("End");
        Check(final.matchId == views[0].matchId && final.state.winner == views[0].state.winner);
        await b.Send(new() { type = "Ping" });
        await b.Read("Pong");
        await restored.socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", timeout.Token);
        for (int i = 0; i < 3; i++)
        {
            clock.Advance(20);
            await next.Send(new() { type = "Ping" });
            await next.Read("Pong");
        }
        using var forgotten = await Peer.JoinLobby(host, a.Key);
        await forgotten.Send(new() { type = "Join", room = "모의대전" });
        Check((await next.Read("Room")).players == 2);
        Pass("victory releases the name immediately and reconnecting after result retention returns to lobby");
    }

    static async Task TestShutdown(WebApplication app, string host)
    {
        using var a = await Peer.JoinLobby(host);
        using var b = await Peer.JoinLobby(host);
        await Start(a, b, "종료");
        var stop = app.StopAsync();
        Check((await a.Read("End")).state.winner == 0);
        await b.Read("End");
        a.Dispose();
        b.Dispose();
        await stop.WaitAsync(TimeSpan.FromSeconds(5));
        Pass("shutdown aborts in-progress matches");
    }

    static async Task<ServerMessage[]> Start(Peer a, Peer b, string name)
    {
        await a.Send(new() { type = "Create", room = name });
        await a.Read("Room");
        await b.Send(new() { type = "Join", room = name });
        var pair = await a.Read("Room");
        await b.Read("Room");
        await Task.WhenAll(a.Ready(pair.matchId), b.Ready(pair.matchId));
        return [await a.Read("State"), await b.Read("State")];
    }

    static void Check(bool ok, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        if (!ok) throw new Exception($"Assertion failed at line {line}");
    }

    static void Pass(string test) => Console.WriteLine($"PASS {test}");

    private sealed class Peer(string token) : IDisposable
    {
        public readonly ClientWebSocket socket = new();
        public string Key => token;

        public static async Task<Peer> JoinLobby(string host, string? credential = null)
        {
            var result = await Connect(host, credential ?? NewKey());
            await result.Read("Rooms");
            return result;
        }

        public static async Task<Peer> Connect(string host, string key)
        {
            using var authenticated = await Login(host, key);
            return await Session(host, authenticated, key);
        }

        public static async Task<Peer> Session(string host, HttpClient authenticated, string key = "")
        {
            Peer peer = new(key);
            peer.socket.Options.SetRequestHeader("Authorization", authenticated.DefaultRequestHeaders.Authorization!.ToString());
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            await peer.socket.ConnectAsync(new UriBuilder(host) { Scheme = "ws", Path = "ws" }.Uri, timeout.Token);
            return peer;
        }

        public Task Ready(string id) => Send(new() { type = "Ready", matchId = id, ready = true, deck = deck });

        public async Task Send(ClientMessage message)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(message, Wire.Json);
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, timeout.Token);
        }

        public async Task<ServerMessage> Read(params string[] expected)
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(7));
            byte[] data = new byte[65536];
            while (true)
            {
                int offset = 0;
                ValueWebSocketReceiveResult part;
                do
                {
                    part = await socket.ReceiveAsync(data.AsMemory(offset), timeout.Token);
                    Check(part.MessageType == WebSocketMessageType.Text);
                    offset += part.Count;
                } while (!part.EndOfMessage);
                var result = JsonSerializer.Deserialize<ServerMessage>(data.AsSpan(0, offset), Wire.Json)!;
                if (expected.Contains(result.type)) return result;
                if (result.type is "Rooms" or "Room" && expected[0] != "End") continue;
                throw new Exception($"Expected {string.Join('/', expected)}, received {result.type}");
            }
        }

        public void Dispose() => socket.Dispose();
    }
}
