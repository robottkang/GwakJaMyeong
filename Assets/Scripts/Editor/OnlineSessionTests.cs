using Lobby;
using NUnit.Framework;
using Room.UI;
using Strategium;
using Swordcraft;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class GameProfileTests
{
    [Test]
    public void OnlyDefaultLoopbackOrExplicitSecureOriginIsAllowed()
    {
        Assert.IsTrue(GameProfile.TryResolve(null, null, out Uri local));
        Assert.IsTrue(local.IsLoopback);
        Assert.AreEqual(3030, local.Port);
        Assert.IsFalse(GameProfile.TryResolve(null, "0", out _));
        Assert.IsFalse(GameProfile.TryResolve(null, "65536", out _));
        Assert.IsFalse(GameProfile.TryResolve("", null, out _));

        UriBuilder remote = new(Uri.UriSchemeHttp, "example.invalid");
        Assert.IsFalse(GameProfile.TryResolve(remote.ToString(), null, out _));
        remote.Scheme = Uri.UriSchemeHttps;
        remote.Port = 443;
        Assert.IsTrue(GameProfile.TryResolve(remote.ToString(), null, out Uri secure));
        Assert.AreEqual(Uri.UriSchemeHttps, secure.Scheme);
        remote.Path = "other";
        Assert.IsFalse(GameProfile.TryResolve(remote.ToString(), null, out _));
        remote.Path = "/";
        remote.UserName = "user";
        Assert.IsFalse(GameProfile.TryResolve(remote.ToString(), null, out _));
    }
}

public class OnlineSessionTests
{
    [UnityTearDown]
    public IEnumerator CloseClient()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator JoinPlayRejoinAndLeave()
    {
        yield return new EnterPlayMode();
        if (Environment.GetEnvironmentVariable("GWAK_TEST_SERVER") != "1")
            Assert.Ignore("Set GWAK_TEST_SERVER=1 to run the local game server test.");

        yield return SceneManager.LoadSceneAsync("Strategium");
        yield return null;
        GameObject.Find("기본 덱").GetComponent<Button>().onClick.Invoke();
        GameConnection client = Object.FindObjectOfType<GameConnection>();
        Object.FindObjectOfType<ServerConnector>().JoinLobby();

        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(35));
        Task check = Play(client, deadline.Token);
        while (!check.IsCompleted && !deadline.IsCancellationRequested) yield return null;
        Assert.IsTrue(check.IsCompleted, "Timed out in " + SceneManager.GetActiveScene().name);
        check.GetAwaiter().GetResult();
    }

    private static async Task Until(Func<bool> ready, CancellationToken token)
    {
        while (!ready()) await Task.Delay(20, token);
    }

    private static async Task Play(GameConnection client, CancellationToken token)
    {
        await Until(() => !client.Online || Object.FindObjectOfType<LobbyManager>() != null, token);
        Assert.IsTrue(client.Connected, client.ConnectionStatus);
        string room = "검증 " + Guid.NewGuid().ToString("N").Substring(0, 8);
        GameObject.Find("InputField (TMP)").GetComponent<TMP_InputField>().text = room;
        Object.FindObjectOfType<LobbyManager>().CreateRoom();
        await Until(() => client.Latest?.type == "Room" && Object.FindObjectOfType<ReadyButton>() != null, token);
        Assert.AreEqual(room, client.Latest.room);
        Assert.AreEqual(1, client.Latest.seat);

        using Peer peer = new(token);
        await peer.Connect();
        Assert.IsTrue((await peer.Read("Rooms")).rooms.Any(item => item.name == room));
        await peer.Send(new ClientMessage { type = "Join", room = room });
        ServerMessage pair = await peer.Read("Room");
        await Until(() => client.Latest?.players == 2, token);
        Assert.AreEqual(2, pair.seat);
        Object.FindObjectOfType<ReadyButton>().Ready();
        Assert.IsTrue((await peer.Read("Room")).opponentReady);
        await peer.Send(new ClientMessage
        {
            type = "Ready", ready = true, deck = DeckRules.StarterDeck, matchId = pair.matchId
        });

        ServerMessage start = await peer.Read("State");
        await Until(() => client.Latest?.type == "State", token);
        Assert.AreEqual(5, client.Latest.state.hand.Length);
        Assert.AreEqual(start.matchId, client.Latest.matchId);
        peer.Drop();
        await Until(() => client.Latest.disconnected, token);
        await peer.Connect();
        ServerMessage other = await peer.Read("State");
        Assert.AreEqual(start.matchId, other.matchId);
        Assert.AreEqual(start.seat, other.seat);
        CollectionAssert.AreEqual(start.state.hand, other.state.hand);
        await Until(() => !client.Latest.disconnected, token);

        for (int i = 0; i < 2; i++)
        {
            bool mine = client.Latest.state.request == "Posture";
            DuelSnapshot choice = mine ? client.Latest.state : other.state;
            Assert.AreEqual("Posture", choice.request);
            ClientMessage message = new()
            {
                type = "Play", matchId = other.matchId, command = new DuelCommand
                {
                    requestId = choice.requestId, type = "Posture", posture = choice.postures & -choice.postures
                }
            };

            if (mine) client.Send(message);
            else await peer.Send(message);
            other = await peer.Read("State");
            await Until(() => client.Latest.state.revision == other.state.revision, token);
        }

        Assert.AreEqual("Plan", client.Latest.state.request);
        client.Send(new ClientMessage
        {
            type = "Play", command = new DuelCommand
            {
                requestId = client.Latest.state.requestId, type = "Plan", cards = new[] { 0, 1, 2 }
            }
        });
        other = await peer.Read("State");
        Assert.IsTrue(other.state.opponent.confirmed);
        Assert.IsTrue(other.state.opponent.plans.All(string.IsNullOrEmpty));
        Assert.IsTrue(other.state.opponent.originals.All(string.IsNullOrEmpty));

        await peer.Send(new ClientMessage { type = "Leave" });
        await peer.Read("Left");
        await Until(() => client.Latest?.type == "End", token);
        Assert.AreEqual("GameOver", client.Latest.state.phase);
        client.Leave();
        await Until(() => Object.FindObjectOfType<LobbyManager>() != null, token);
        string secondRoom = room + " 신규";
        await peer.Send(new ClientMessage { type = "Create", room = secondRoom });
        await Until(() => client.Rooms.Any(item => item.name == secondRoom), token);
        TMP_InputField search = GameObject.Find("Search InputField").GetComponent<TMP_InputField>();
        search.text = secondRoom;
        Assert.AreEqual(1, Object.FindObjectsOfType<RoomItem>().Length);
        search.text = room + " 미등록";
        Assert.IsEmpty(Object.FindObjectsOfType<RoomItem>());
        client.BackToDeck();
        await Until(() => SceneManager.GetActiveScene().name == "Strategium", token);
        await Until(() => Object.FindObjectOfType<Inventory>().Content.Length == 11, token);
        Assert.IsFalse(client.Online);
    }

    // 두 번째 클라이언트는 별도 프로필과 소켓으로 접속한다.
    private sealed class Peer : IDisposable
    {
        private readonly CancellationToken token;
        private readonly GameProfile profile = new();
        private ClientWebSocket socket;

        public Peer(CancellationToken token) => this.token = token;

        public async Task Connect()
        {
            socket = await profile.ConnectAsync(token);
        }

        public Task Send(ClientMessage message)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
            return socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
        }

        public async Task<ServerMessage> Read(string expected)
        {
            byte[] buffer = new byte[4096];
            using MemoryStream data = new();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                Assert.AreEqual(WebSocketMessageType.Text, result.MessageType);
                data.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            var message = JsonUtility.FromJson<ServerMessage>(Encoding.UTF8.GetString(data.ToArray()));
            Assert.AreEqual(expected, message.type, message.message);
            return message;
        }

        public void Drop()
        {
            socket.Abort();
            Dispose();
        }

        public void Dispose() => socket?.Dispose();
    }
}
