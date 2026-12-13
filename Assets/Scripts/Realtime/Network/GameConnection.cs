using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Swordcraft
{
    public class GameConnection : MonoBehaviour
    {
        public GameProfile Profile { get; } = new();
        public string[] Deck { get; private set; }
        public int Difficulty { get; private set; }
        public bool Online { get; private set; }
        public bool Connected { get; private set; }
        public string ConnectionStatus { get; private set; } = string.Empty;
        public ServerMessage Latest { get; private set; }
        public RoomInfo[] Rooms { get; private set; } = Array.Empty<RoomInfo>();

        public event Action<ServerMessage> Received;
        public event Action<string> StatusChanged;

        private CancellationTokenSource session;
        private ClientWebSocket socket;
        private readonly SemaphoreSlim sender = new(1, 1);
        private string scene = "Strategium";
        private bool leaving;
        private float lastPacket, nextPing, leaveDeadline;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            Disconnect();
        }

        private void Update()
        {
            if (leaving && Time.realtimeSinceStartup >= leaveDeadline)
            {
                BackToDeck();
                return;
            }

            if (!Connected) return;
            if (Time.realtimeSinceStartup - lastPacket > 22f) socket.Abort();
            else if (Time.realtimeSinceStartup >= nextPing)
            {
                nextPing = Time.realtimeSinceStartup + 8f;
                Send(new ClientMessage { type = "Ping" });
            }
        }

        public void PlayBot(string[] deck, int difficulty)
        {
            if (Online || !DeckValidator.IsValid(deck) || difficulty < 0 || difficulty > 2) return;

            Deck = (string[])deck.Clone();
            Difficulty = difficulty;
            ChangeScene("Room");
        }

        public void JoinLobby(string[] deck)
        {
            if (Online || !DeckValidator.IsValid(deck)) return;

            Deck = (string[])deck.Clone();
            Online = true;
            session = new CancellationTokenSource();
            SetStatus("서버에 연결하고 있습니다.");
            Run(session.Token).Forget();
        }

        private async UniTask Run(CancellationToken token)
        {
            bool entered = false;
            float retryUntil = 0f;
            while (!token.IsCancellationRequested)
            {
                ClientWebSocket client = null;
                bool refused = false;
                try
                {
                    ServerMessage initial;
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(10000);
                        socket = client = await Profile.ConnectAsync(timeout.Token);
                        initial = await Read(client, timeout.Token);
                        if (initial.type != "Rooms" && initial.type != "Room" &&
                            initial.type != "State" && initial.type != "End") throw new InvalidDataException();
                    }

                    token.ThrowIfCancellationRequested();
                    Connected = entered = true;
                    retryUntil = 0f;
                    nextPing = Time.realtimeSinceStartup + 8f;
                    SetStatus(string.Empty);
                    Handle(initial);

                    while (!token.IsCancellationRequested)
                    {
                        ServerMessage message = await Read(client, token);
                        token.ThrowIfCancellationRequested();
                        Handle(message);
                    }
                }
                catch (Exception error) when (error is WebSocketException || error is OperationCanceledException ||
                    error is IOException || error is UnauthorizedAccessException || error is InvalidDataException ||
                    error is ArgumentException || error is ObjectDisposedException || error is PlatformNotSupportedException)
                {
                    refused = client?.CloseStatus == WebSocketCloseStatus.PolicyViolation;
                }
                finally
                {
                    client?.Dispose();
                    if (socket == client)
                    {
                        Connected = false;
                        socket = null;
                    }
                }

                if (token.IsCancellationRequested) return;
                if (leaving)
                {
                    BackToDeck();
                    return;
                }

                if (!entered)
                {
                    Disconnect();
                    SetStatus(refused ? "접속 중인 프로필입니다. 임시 프로필로 바꿔 주세요." :
                        "연결 실패. 게임 서버와 프로필을 확인해 주세요.");
                    return;
                }

                if (retryUntil == 0f) retryUntil = Time.realtimeSinceStartup + 60f;
                if (Time.realtimeSinceStartup >= retryUntil)
                {
                    SetStatus("재연결 시간이 지났습니다. 나가기를 눌러 덱 화면으로 돌아가세요.");
                    return;
                }

                SetStatus("연결이 끊겼습니다. 재접속 중입니다.");
                await UniTask.Delay(1500, ignoreTimeScale: true, cancellationToken: token);
            }
        }

        private static async Task<ServerMessage> Read(ClientWebSocket client, CancellationToken token)
        {
            byte[] buffer = new byte[4096];
            using MemoryStream data = new();
            WebSocketReceiveResult result;
            do
            {
                result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                if (result.MessageType != WebSocketMessageType.Text || data.Length + result.Count > 131072)
                    throw new InvalidDataException();
                data.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            string json = Encoding.UTF8.GetString(data.GetBuffer(), 0, (int)data.Length);
            return JsonUtility.FromJson<ServerMessage>(json) ?? throw new InvalidDataException();
        }

        private void Handle(ServerMessage message)
        {
            lastPacket = Time.realtimeSinceStartup;
            switch (message.type)
            {
                case "Pong":
                    return;
                case "Rooms":
                case "Left":
                    Latest = null;
                    leaving = false;
                    Rooms = message.rooms ?? Array.Empty<RoomInfo>();
                    ChangeScene("Lobby");
                    break;
                case "Room":
                case "State":
                case "End":
                    Latest = message;
                    ChangeScene("Room");
                    break;
            }

            Received?.Invoke(message);
        }

        public void Send(ClientMessage message)
        {
            if (!Connected || leaving) return;

            if (message.type == "Ready") message.deck = Deck;
            if ((message.type == "Ready" || message.type == "Play") && string.IsNullOrEmpty(message.matchId))
                message.matchId = Latest?.matchId;
            Send(socket, JsonUtility.ToJson(message), session.Token).Forget();
        }

        private async UniTask Send(ClientWebSocket client, string json, CancellationToken token)
        {
            await sender.WaitAsync(token);
            try
            {
                if (client != socket || !Connected) return;

                byte[] data = Encoding.UTF8.GetBytes(json);
                await client.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, token);
            }
            catch (Exception error) when (error is WebSocketException || error is IOException ||
                error is InvalidOperationException || error is OperationCanceledException)
            {
                if (client == socket) client.Abort();
            }
            finally
            {
                sender.Release();
            }
        }

        public void Leave()
        {
            if (!Connected || Latest == null)
            {
                BackToDeck();
                return;
            }

            if (leaving) return;
            Send(new ClientMessage { type = "Leave" });
            leaving = true;
            leaveDeadline = Time.realtimeSinceStartup + 5f;
        }

        public void BackToDeck()
        {
            Disconnect();
            ChangeScene("Strategium");
        }

        private void Disconnect()
        {
            Online = Connected = leaving = false;
            Latest = null;
            Rooms = Array.Empty<RoomInfo>();
            session?.Cancel();
            session?.Dispose();
            session = null;
            socket?.Dispose();
            socket = null;
            ConnectionStatus = string.Empty;
        }

        private void SetStatus(string message)
        {
            ConnectionStatus = message;
            StatusChanged?.Invoke(message);
        }

        private void ChangeScene(string target)
        {
            if (scene == target) return;

            scene = target;
            SceneManager.LoadScene(target);
        }
    }
}
