using System;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Swordcraft
{
    public class GameProfile
    {
        [Serializable]
        private class Login
        {
            public string token = null;
            public int expiresIn = 0;
        }

        private readonly bool test = Environment.GetEnvironmentVariable("GWAK_TEST_SERVER") == "1";
        private readonly Uri server;
        private string deviceKey, guestKey, session;
        private double expiresAt;

        public Uri Server => server ?? throw new InvalidDataException("게임 서버 설정이 잘못되었습니다.");
        public bool Temporary { get; private set; }

        public GameProfile()
        {
            string endpoint = Environment.GetEnvironmentVariable("GWAK_GAME_URL");
            string port = Environment.GetEnvironmentVariable("GWAK_GAME_PORT");
            if (TryResolve(endpoint, port, out Uri address) && (!test || address.IsLoopback))
                server = address;
        }

        public static bool TryResolve(string endpoint, string port, out Uri address)
        {
            address = null;
            if (endpoint != null)
            {
                if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri value) ||
                    !value.IsWellFormedOriginalString() || value.Scheme != Uri.UriSchemeHttps ||
                    value.UserInfo.Length > 0 || value.PathAndQuery != "/" ||
                    value.Fragment.Length > 0 || value.Port <= 0) return false;

                address = value;
                return true;
            }

            if (port == null) port = "3030";
            if (!Regex.IsMatch(port, @"\A[0-9]{1,5}\z") || !int.TryParse(port, out int number) ||
                number < 1 || number > 65535) return false;

            address = new UriBuilder(Uri.UriSchemeHttp, IPAddress.Loopback.ToString(), number).Uri;
            return true;
        }

        public void Switch()
        {
            Temporary = !Temporary;
            session = null;
        }

        public async Task<ClientWebSocket> ConnectAsync(CancellationToken token)
        {
            string header = await Authorize(token, true);
            var socket = new ClientWebSocket();
            try
            {
                if (Server.IsLoopback) socket.Options.Proxy = null;
                socket.Options.SetRequestHeader("Authorization", header);
                Uri address = new UriBuilder(Server)
                {
                    Scheme = Server.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
                    Path = "/ws"
                }.Uri;
                await socket.ConnectAsync(address, token);
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        // 기기 키는 로그인에만 사용한다. REST 및 대전 연결에 쓰는 세션은 메모리에만 보관한다.
        internal async UniTask<string> Authorize(CancellationToken token, bool renew = false)
        {
            token.ThrowIfCancellationRequested();
            if (!renew && session != null && Time.realtimeSinceStartupAsDouble < expiresAt)
                return "Bearer " + session;

            using UnityWebRequest request = new(new Uri(Server, "auth/login"), "POST");
            request.downloadHandler = new DownloadHandlerBuffer();
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{}"));
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + DeviceKey());
            request.timeout = 5;
            request.redirectLimit = 0;
            try
            {
                await request.SendWebRequest().WithCancellation(token);
            }
            catch (UnityWebRequestException)
            {
                throw new IOException("게임 서버에 로그인할 수 없습니다.");
            }

            Login login = JsonUtility.FromJson<Login>(request.downloadHandler.text);
            if (login == null || !ValidKey(login.token) || login.expiresIn <= 0)
                throw new InvalidDataException("세션 정보를 확인할 수 없습니다.");

            session = login.token;
            expiresAt = Time.realtimeSinceStartupAsDouble + Math.Max(0, login.expiresIn - 30);
            return "Bearer " + session;
        }

        // 테스트와 임시 참가자는 디스크의 기본 프로필을 읽거나 갱신하지 않는다.
        private string DeviceKey()
        {
            if (Temporary) return guestKey ??= GenerateKey();
            return deviceKey ??= test ? GenerateKey() : LoadDeviceKey();
        }

        private static string GenerateKey()
        {
            byte[] bytes = new byte[32];
            using RandomNumberGenerator generator = RandomNumberGenerator.Create();
            generator.GetBytes(bytes);
            return Hex(bytes);
        }

        private static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        private static bool ValidKey(string key) => key != null && Regex.IsMatch(key, @"\A[0-9a-f]{64}\z");

        private string LoadDeviceKey()
        {
            using SHA256 hash = SHA256.Create();
            string serverId = Hex(hash.ComputeHash(Encoding.UTF8.GetBytes(Server.AbsoluteUri)));
            string path = Path.Combine(Application.persistentDataPath, $"swordcraft-{serverId}.key");
            if (!File.Exists(path))
            {
                using FileStream file = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using StreamWriter writer = new(file);
                string key = GenerateKey();
                writer.Write(key);
                return key;
            }

            string saved = File.ReadAllText(path);
            if (!ValidKey(saved)) throw new InvalidDataException();
            return saved;
        }
    }
}
