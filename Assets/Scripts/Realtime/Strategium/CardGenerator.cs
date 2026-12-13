using UnityEngine;
using Card;

namespace Strategium
{
    public class CardGenerator : MonoBehaviour
    {
        [SerializeField]
        private CardData cardData;
        [SerializeField]
        private GameObject card;

        public CardData CardData => cardData;

        private void Awake()
        {
            for (int i = 0; i < DeckRules.CopyLimit; i++)
            {
                var generatedCard = Instantiate(card, transform);
                generatedCard.GetComponent<DeckBuildingCard>().CardData = cardData;
            }
        }
    }
}
