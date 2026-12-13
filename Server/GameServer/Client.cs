using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;

namespace Swordcraft.Server;

internal sealed class Client(string profile, string digest, WebSocket socket)
{
    private readonly Channel<byte[]> outbound = Channel.CreateBounded<byte[]>(32);
    private long window;
    private int messages;
    private long lastSeen;
    public string Profile => profile;
    public string Digest => digest;
    public long LastSeen => Interlocked.Read(ref lastSeen);

    public bool Accept(long now)
    {
        Interlocked.Exchange(ref lastSeen, now);
        if (now - window >= 1000)
        {
            window = now;
            messages = 0;
        }
        return ++messages <= 30;
    }

    public void Send(ServerMessage message)
    {
        // 이미 세션 만료로 닫는 중이라면 종료 프레임 전송을 중단하지 않는다.
        if (!outbound.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(message, Wire.Json)) &&
            outbound.Writer.TryComplete()) Abort();
    }

    public void Error(string text) => Send(new ServerMessage { type = "Error", message = text });
    public void Abort() => socket.Abort();
    public void Finish() => outbound.Writer.TryComplete();

    public async Task Run(Lobby lobby, CancellationToken aborted)
    {
        if (!lobby.Connect(this))
        {
            await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "Already connected", aborted);
            return;
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        WebSocketCloseStatus status = WebSocketCloseStatus.NormalClosure;
        try
        {
            Task writer = Write(lifetime.Token);
            Task<WebSocketCloseStatus> reader = Read(lobby, lifetime.Token);
            try
            {
                if (await Task.WhenAny(reader, writer) == writer)
                {
                    // 서버 종료 시 마지막 결과가 전달된 다음 클라이언트의 종료 응답을 기다린다.
                    await writer;
                    if (socket.State == WebSocketState.Open)
                        await socket.CloseOutputAsync(WebSocketCloseStatus.EndpointUnavailable, "", aborted);
                    lifetime.CancelAfter(TimeSpan.FromSeconds(2));
                }
                status = await reader;
            }
            finally
            {
                lobby.Disconnect(this);
                Finish();
                await writer;
            }
        }
        catch (Exception error) when (error is WebSocketException or OperationCanceledException or IOException)
        {
            return;
        }
        if (socket.State is WebSocketState.CloseReceived or WebSocketState.Open)
            await socket.CloseOutputAsync(status, "", aborted);
    }

    private async Task<WebSocketCloseStatus> Read(Lobby lobby, CancellationToken token)
    {
        byte[] buffer = new byte[8192];
        while (true)
        {
            int size = 0;
            ValueWebSocketReceiveResult part;
            do
            {
                if (size == buffer.Length) return WebSocketCloseStatus.MessageTooBig;
                part = await socket.ReceiveAsync(buffer.AsMemory(size), token);
                if (part.MessageType == WebSocketMessageType.Close) return WebSocketCloseStatus.NormalClosure;
                if (part.MessageType != WebSocketMessageType.Text) return WebSocketCloseStatus.InvalidMessageType;
                size += part.Count;
            } while (!part.EndOfMessage);

            if (!Accept(lobby.Now)) return WebSocketCloseStatus.PolicyViolation;
            try
            {
                var message = JsonSerializer.Deserialize<ClientMessage>(buffer.AsSpan(0, size), Wire.Json);
                if (message == null) Error("요청 내용을 확인하세요.");
                else lobby.Receive(this, message);
            }
            catch (JsonException)
            {
                Error("메시지 형식을 확인하세요.");
            }
        }
    }

    private async Task Write(CancellationToken token)
    {
        try
        {
            await foreach (byte[] bytes in outbound.Reader.ReadAllAsync(token))
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, deadline.Token);
            }
        }
        finally
        {
            if (!outbound.Reader.Completion.IsCompleted)
                socket.Abort();
        }
    }
}
