using System.Security.Cryptography;
using System.Text;

namespace Swordcraft.Server;

internal sealed class ProfileSessions(GameDatabase db, TimeProvider clock)
{
    private const int lifetime = 1800;
    private readonly Lock gate = new();
    private readonly Dictionary<string, Session> active = new();
    private sealed record Session(string Profile, long Created);

    // 원본 기기 키와 세션 토큰은 저장하지 않는다. 두 자격 증명이 같은 값을 써도 용도가 섞이지 않는다.
    public static string Credential(HttpRequest request)
    {
        string auth = request.Headers.Authorization.ToString();
        if (auth.Length != 71 || !auth.StartsWith("Bearer ", StringComparison.Ordinal) ||
            auth.AsSpan(7).ContainsAnyExcept("0123456789abcdef"))
            throw Unauthorized();

        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(auth[7..])));
    }

    public object Login(HttpRequest request)
    {
        string id = db.Profile(Credential(request));
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
        lock (gate)
            active.Add(digest, new Session(id, clock.GetTimestamp()));
        return new { id, token, expiresIn = lifetime };
    }

    public string Require(string digest)
    {
        lock (gate)
        {
            if (!active.TryGetValue(digest, out var session) || Expired(session)) throw Unauthorized();
            return session.Profile;
        }
    }

    public bool Valid(string digest)
    {
        lock (gate)
            return active.TryGetValue(digest, out var session) && !Expired(session);
    }

    public void Logout(string digest)
    {
        lock (gate) active.Remove(digest);
    }

    public void Prune()
    {
        lock (gate)
            foreach (var (digest, session) in active)
                if (Expired(session)) active.Remove(digest);
    }

    private bool Expired(Session session) => clock.GetElapsedTime(session.Created).TotalSeconds >= lifetime;
    private static RequestError Unauthorized() => new(401, "세션이 만료되었거나 올바르지 않습니다.");
}
