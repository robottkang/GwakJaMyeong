using System.Collections;
using Swordcraft;
using TMPro;
using UnityEngine;

namespace Strategium
{
    public class ServerConnector : MonoBehaviour
    {
        [SerializeField]
        private TextMeshProUGUI loadingButtonText;
        private Inventory inventory;
        public GameConnection Connection { get; private set; }

        public void Initialize(Inventory inventory)
        {
            this.inventory = inventory;
            Connection = FindObjectOfType<GameConnection>();
            if (Connection == null)
                Connection = new GameObject(nameof(GameConnection)).AddComponent<GameConnection>();

            Connection.StatusChanged += ShowStatus;
            if (Connection.Deck != null) StartCoroutine(RestoreDeck());
        }

        private void OnDestroy()
        {
            if (Connection != null) Connection.StatusChanged -= ShowStatus;
        }

        private IEnumerator RestoreDeck()
        {
            // 각 카드가 원래 위치를 기록한 뒤 이전 대전의 덱을 복구한다.
            yield return null;
            if (inventory.Content.Length == 0) inventory.TryLoad(Connection.Deck);
        }

        private void ShowStatus(string message)
        {
            loadingButtonText.text = Connection.Online ? "연결 중..." : "로비 입장";
        }

        public void JoinLobby()
        {
            Connection.JoinLobby(inventory.Codes);
        }

        public void PlayBot(int difficulty)
        {
            Connection.PlayBot(inventory.Codes, difficulty);
        }
    }
}
