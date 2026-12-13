using Swordcraft.Server;

string data = Path.Combine(Directory.GetCurrentDirectory(), "data");
Directory.CreateDirectory(data);
string filename = Path.Combine(data, "swordcraft.sqlite");
var cards = Wire.LoadCards();

if (args is ["--import", var path, "--owner", var owner])
{
    try
    {
        int count = new GameDatabase(filename, cards).ImportLegacy(path, owner);
        Console.WriteLine($"덱 {count}개를 가져왔습니다.");
    }
    catch (RequestError error)
    {
        Console.Error.WriteLine(error.Message);
        Environment.ExitCode = 1;
    }
    return;
}

if (args.Length != 0) throw new ArgumentException("서버 인수를 확인하세요.");
if (!int.TryParse(Environment.GetEnvironmentVariable("GWAK_GAME_PORT") ?? "3030", out int port) ||
    port is < 1 or > 65535)
    throw new ArgumentException("GWAK_GAME_PORT의 허용 범위는 1~65535입니다.");

string? proxyHost = Environment.GetEnvironmentVariable("GWAK_GAME_HOST");
if (proxyHost != null && (!Uri.TryCreate(Uri.UriSchemeHttps + Uri.SchemeDelimiter + proxyHost, UriKind.Absolute, out var origin)
    || origin.UserInfo.Length != 0 || !string.Equals(origin.Authority, proxyHost, StringComparison.OrdinalIgnoreCase)))
    throw new ArgumentException("GWAK_GAME_HOST에는 HTTPS 프록시 호스트와 선택적 포트만 설정하세요.");

await using var app = GameHost.Create(filename, cards, port, proxyHost: proxyHost);
app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine($"Swordcraft 로컬 서버 실행 중 (포트 {port})"));
await app.RunAsync();
