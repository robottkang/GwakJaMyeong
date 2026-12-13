using System;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using Card;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Strategium
{
    [Serializable]
    public class SavedDeck
    {
        public string name;
        public string[] cards;
    }

    public class DeckService
    {
        public class Error : Exception
        {
            public Error(string message) : base(message) { }
        }

        [Serializable]
        private class DeckList { public SavedDeck[] decks = null; }
        [Serializable]
        private class CardInfo { public string code = null; }
        [Serializable]
        private class Catalog { public CardInfo[] cards = null; }
        [Serializable]
        private class DeckContents { public string[] cards; }
        [Serializable]
        private class DeckName { public string name; }

        private readonly CancellationToken token;
        private readonly Uri server;

        public DeckService(CancellationToken token)
        {
            this.token = token;
            if (!int.TryParse(Environment.GetEnvironmentVariable("GWAK_DECK_PORT"), out int port) ||
                port < 1 || port > 65535) port = 3000;

            server = new UriBuilder(Uri.UriSchemeHttp, IPAddress.Loopback.ToString(), port).Uri;
        }

        private static string Path(string name)
        {
            if (!DeckRules.TryName(name, out string trimmed) || trimmed != name)
                throw new ArgumentException(nameof(name));

            return "decks/" + Uri.EscapeDataString(name);
        }

        private static bool IsValid(SavedDeck deck)
        {
            return deck != null && DeckRules.TryName(deck.name, out string name) && name == deck.name &&
                DeckRules.IsValid(deck.cards);
        }

        public async UniTask<SavedDeck[]> List()
        {
            Catalog catalog = JsonUtility.FromJson<Catalog>(await Send("GET", "cards"));
            if (catalog?.cards == null || !catalog.cards.Select(card => card?.code).OrderBy(code => code)
                .SequenceEqual(Enum.GetNames(typeof(CardData.CardCode)).OrderBy(code => code)))
                throw new Error("카드 목록이 게임과 다릅니다. 서버 버전을 확인해 주세요.");

            DeckList list = JsonUtility.FromJson<DeckList>(await Send("GET", "decks"));
            if (list?.decks == null || !list.decks.All(IsValid) ||
                list.decks.Select(deck => deck.name).Distinct().Count() != list.decks.Length)
                throw new Error("저장된 덱 목록을 확인할 수 없습니다.");

            return list.decks;
        }

        public UniTask<SavedDeck> Load(string name) => Read("GET", Path(name), name);

        public UniTask<SavedDeck> Save(string name, string[] cards, bool overwrite = false)
        {
            if (!DeckRules.IsValid(cards)) throw new ArgumentException(nameof(cards));
            return Read("PUT", Path(name), name, new DeckContents { cards = cards }, !overwrite);
        }

        public UniTask<SavedDeck> Rename(string name, string newName)
        {
            Path(newName);
            return Read("POST", Path(name) + "/rename", newName, new DeckName { name = newName });
        }

        public async UniTask Delete(string name)
        {
            await Send("DELETE", Path(name));
        }

        private async UniTask<SavedDeck> Read(string method, string path, string name, object body = null, bool create = false)
        {
            SavedDeck deck = JsonUtility.FromJson<SavedDeck>(await Send(method, path, body, create));
            if (!IsValid(deck) || deck.name != name)
                throw new Error("서버에서 받은 덱을 확인할 수 없습니다.");
            return deck;
        }

        private async UniTask<string> Send(string method, string path, object body = null, bool create = false)
        {
            token.ThrowIfCancellationRequested();
            using UnityWebRequest request = new(new Uri(server, path), method);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 5;
            request.redirectLimit = 0;
            if (create) request.SetRequestHeader("If-None-Match", "*");
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                request.SetRequestHeader("Content-Type", "application/json");
            }

            try
            {
                await request.SendWebRequest().WithCancellation(token);
                return request.downloadHandler.text;
            }
            catch (UnityWebRequestException)
            {
                string message = request.responseCode switch
                {
                    404 => "덱을 찾지 못했습니다. 목록을 새로고침해 주세요.",
                    409 or 412 => "이미 사용 중인 이름입니다. 다른 이름을 입력해 주세요.",
                    400 => "덱 이름과 카드 구성을 확인해 주세요.",
                    _ => "덱 서버에 연결할 수 없습니다. 로컬 서버를 실행하고 다시 시도해 주세요."
                };
                throw new Error(message);
            }
        }
    }
}
