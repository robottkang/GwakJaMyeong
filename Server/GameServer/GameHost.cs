using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.Data.Sqlite;

namespace Swordcraft.Server;

public static partial class Wire
{
    public static readonly JsonSerializerOptions Json = new()
    {
        IncludeFields = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        MaxDepth = 12
    };

    private sealed record Catalog(CardDefinition[] Cards);

    public static CardDefinition[] LoadCards()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "cards.json");
        return JsonSerializer.Deserialize<Catalog>(File.ReadAllBytes(path), Json)!.Cards;
    }

    [GeneratedRegex(@"\A[가-힣A-Za-z0-9 _-]{1,24}\z")]
    private static partial Regex ValidName();

    public static string Name(string? value)
    {
        var name = value?.Trim().Normalize(NormalizationForm.FormC);
        if (string.IsNullOrEmpty(name) || !ValidName().IsMatch(name))
            throw new RequestError(400, "이름은 한글, 영문, 숫자, 공백, _ 또는 -를 사용해 1~24자로 입력하세요.");
        return name;
    }
}

public static class GameHost
{
    private sealed record SaveRequest(string[] Cards);
    private sealed record RenameRequest(string Name);

    public static WebApplication Create(string filename, CardDefinition[] cards, int port,
        TimeProvider? clock = null, string? proxyHost = null)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Host.UseConsoleLifetime();
        builder.WebHost.UseKestrelCore();
        builder.Services.AddRouting();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = 8192;
            options.Limits.MaxConcurrentConnections = 128;
            options.Limits.MaxConcurrentUpgradedConnections = 64;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
            options.Listen(IPAddress.Loopback, port);
        });
        var db = new GameDatabase(filename, cards);
        clock ??= TimeProvider.System;
        var sessions = new ProfileSessions(db, clock);
        var lobby = new Lobby(db, cards, clock, sessions);
        builder.Services.AddSingleton(lobby);
        builder.Services.AddHostedService(_ => lobby);

        var app = builder.Build();
        app.UseRouting();
        app.Lifetime.ApplicationStopping.Register(lobby.Shutdown);
        app.UseWebSockets();
        var requests = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 120,
            TokensPerPeriod = 120,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            AutoReplenishment = true
        });
        app.Lifetime.ApplicationStopped.Register(requests.Dispose);
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            int localPort = context.Connection.LocalPort;
            context.Response.Headers.CacheControl = "no-store";
            try
            {
                using var permit = requests.AttemptAcquire();
                if (!permit.IsAcquired)
                    throw new RequestError(429, "잠시 후 다시 시도하세요.");

                string? host = request.Host.Value;
                bool proxy = proxyHost != null && string.Equals(proxyHost, host, StringComparison.OrdinalIgnoreCase)
                    && request.Headers["X-Forwarded-Proto"] == "https";
                if ((!proxy && host != $"{IPAddress.Loopback}:{localPort}" && host != $"localhost:{localPort}" &&
                    !(localPort == 80 && (host == IPAddress.Loopback.ToString() || host == "localhost"))) ||
                    request.Headers.ContainsKey("Origin") || request.Headers["Sec-Fetch-Site"] == "cross-site")
                    throw new RequestError(403, "같은 PC의 게임 클라이언트만 연결할 수 있습니다.");

                if (context.GetEndpoint() != null && request.Path != "/cards" && request.Path != "/auth/login")
                {
                    string digest = ProfileSessions.Credential(request);
                    context.Items["profile"] = sessions.Require(digest);
                    context.Items["digest"] = digest;
                }
                if (request.Path.StartsWithSegments("/decks") &&
                    request.Method is "PUT" or "POST" && !request.HasJsonContentType())
                    throw new RequestError(415, "JSON 요청이 필요합니다.");

                await next();
            }
            catch (Exception error) when (!context.Response.HasStarted &&
                error is RequestError or JsonException or BadHttpRequestException or SqliteException)
            {
                (int status, string message) = error switch
                {
                    RequestError failure => (failure.Status, failure.Message),
                    BadHttpRequestException bad => (bad.StatusCode, "요청을 확인하세요."),
                    SqliteException => (503, "데이터베이스 요청에 실패했습니다."),
                    _ => (400, "JSON 요청을 확인하세요.")
                };
                context.Response.StatusCode = status;
                await context.Response.WriteAsJsonAsync(new { error = message });
            }
        });

        app.MapPost("/auth/login", (HttpContext c) => sessions.Login(c.Request));
        app.MapPost("/auth/logout", (HttpContext c) =>
        {
            sessions.Logout((string)c.Items["digest"]!);
            return Results.NoContent();
        });
        app.MapGet("/cards", () => Results.Json(new { cards }, Wire.Json));
        app.MapGet("/me", (HttpContext c) => new { id = Profile(c) });
        app.MapGet("/decks", (HttpContext c) => new { decks = db.List(Profile(c)) });
        app.MapGet("/decks/{name}", (HttpContext c, string name) => db.Get(Profile(c), Wire.Name(name)));
        app.MapPut("/decks/{name}", async (HttpContext c, string name) =>
        {
            var request = await Body<SaveRequest>(c);
            var deck = new Deck(Wire.Name(name), request.Cards);
            bool created = db.Save(Profile(c), deck, c.Request.Headers.IfNoneMatch == "*");
            return Results.Json(deck, statusCode: created ? 201 : 200);
        });
        app.MapPost("/decks/{name}/rename", async (HttpContext c, string name) =>
        {
            var request = await Body<RenameRequest>(c);
            return db.Rename(Profile(c), Wire.Name(name), Wire.Name(request.Name));
        });
        app.MapDelete("/decks/{name}", (HttpContext c, string name) =>
        {
            name = Wire.Name(name);
            db.Delete(Profile(c), name);
            return new { name };
        });
        app.MapGet("/ws", async (HttpContext c) =>
        {
            if (!c.WebSockets.IsWebSocketRequest)
                throw new RequestError(400, "WebSocket 연결이 필요합니다.");
            using var socket = await c.WebSockets.AcceptWebSocketAsync();
            var client = new Client(Profile(c), (string)c.Items["digest"]!, socket);
            await client.Run(lobby, c.RequestAborted);
        });
        return app;
    }

    private static string Profile(HttpContext c) => (string)c.Items["profile"]!;

    private static async Task<T> Body<T>(HttpContext c) where T : class
    {
        return await JsonSerializer.DeserializeAsync<T>(c.Request.Body, Wire.Json, c.RequestAborted)
            ?? throw new RequestError(400, "요청 내용을 확인하세요.");
    }
}
