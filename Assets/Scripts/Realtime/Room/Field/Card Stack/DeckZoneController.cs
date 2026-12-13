using System.Collections.Generic;
using UnityEngine;
using EasyButtons;
using Card;

namespace Room
{
    public class DeckZoneController : MonoBehaviour
    {
        [Header("- Reference")]
        [SerializeField]
        private CardStackController cardStackController;
        [SerializeField]
        private DustZoneController dustZoneController;

        [Header("- Setting")]
        [SerializeField]
        private int firstDrawCount = 5;
        [SerializeField]
        private int defaultDrawCount = 3;

        private static List<CardData> selectedDeck = new(11);

        public static void SelectDeck(List<CardData> cards)
        {
            selectedDeck = new(cards);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSelection()
        {
            selectedDeck.Clear();
        }

        private List<CardData> deck = new(11);

        public CardData[] Deck => deck.ToArray();
        
        
        private void Awake()
        {
            PhaseEventBus.Subscribe(Phase.Opening, () => Draw(firstDrawCount));
            PhaseEventBus.Subscribe(Phase.Draw, () => Draw(defaultDrawCount));
        }

        private void Start()
        {
            SetDeck(Shuffle(selectedDeck));

            cardStackController.OnDrawCard.AddListener(() =>
            {
                int deckIndex = deck.Count - 1;
                HandManager.Instance.AddCard(deck[deckIndex]);
                deck.RemoveAt(deckIndex);
            });
        }

        /// <summary>
        /// Shuffle the cards
        /// </summary>
        /// <param name="cards">the cards to shuffle</param>
        /// <returns>return the shuffled cards</returns>
        public static List<CardData> Shuffle(List<CardData> cards)
        {
            List<CardData> resultCardsList = new(cards);

            var count = resultCardsList.Count;
            var last = count - 1;
            for (var i = 0; i < last; ++i)
            {
                var r = Random.Range(i, count);
                var tmp = resultCardsList[i];
                resultCardsList[i] = resultCardsList[r];
                resultCardsList[r] = tmp;
            }
            return resultCardsList;
        }

        public void SetDeck(List<CardData> cards)
        {
            deck = new(cards);
        }

        public void Draw(int count)
        {
            if (deck.Count < defaultDrawCount)
            {
                deck.AddRange(dustZoneController.CardsInDust);
                dustZoneController.EmptyDust();
                deck = Shuffle(deck);
                cardStackController.StackCard(9);
            }

            cardStackController.DrawCard(count);
        }
    }
}