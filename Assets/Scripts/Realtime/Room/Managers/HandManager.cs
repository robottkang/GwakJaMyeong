using Card;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Room
{
    public class HandManager : MonoBehaviour
    {
        [SerializeField]
        private GameObject handCardPrefab;
        [SerializeField]
        private ObjectPool pool;
        private PlayerController player;
        private Dictionary<string, CardData> cards;
        private readonly Dictionary<int, RoomCard> visible = new();

        public void Initialize(PlayerController player, Dictionary<string, CardData> cards)
        {
            this.player = player;
            this.cards = cards;
        }

        public void Show(string[] hand, int[] draft)
        {
            foreach (var pair in visible.ToArray())
            {
                if (!player.CanPlan) pair.Value.CancelDrag();
                if (pair.Key < hand.Length && draft?.Contains(pair.Key) != true &&
                    cards[hand[pair.Key]] == pair.Value.CardData) continue;

                pool.ReturnObject(pair.Value.gameObject);
                visible.Remove(pair.Key);
            }

            for (int i = 0; i < hand.Length; ++i)
            {
                if (draft?.Contains(i) == true || visible.ContainsKey(i)) continue;
                GameObject item = pool.GetObject(transform);
                item.GetComponent<RectTransform>().sizeDelta = handCardPrefab.GetComponent<RectTransform>().sizeDelta * 0.8f;
                RoomCard card = item.GetComponent<RoomCard>();
                card.Initialize(player, i, cards[hand[i]]);
                visible.Add(i, card);
            }
        }
    }
}
