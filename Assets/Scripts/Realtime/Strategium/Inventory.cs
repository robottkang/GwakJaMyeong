using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Card;

namespace Strategium
{
    public class Inventory : MonoBehaviour, IDropHandler
    {
        private static List<GameObject> content = new();
        public static GameObject[] Content => content.ToArray();
        [SerializeField]
        private int maxCardCount = 11;

        private void Awake()
        {
            content.Clear();
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag != null && eventData.pointerDrag.TryGetComponent(out DeckBuildingCard card))
                AddCard(card);
        }

        public void AddCard(DeckBuildingCard card)
        {
            bool isInDeck = content.Contains(card.gameObject);
            if (!isInDeck && content.Count >= maxCardCount) return;

            card.transform.SetParent(transform);
            card.addedToInventory = true;
            if (!isInDeck) content.Add(card.gameObject);
            SortChildren();
        }

        public static void RemoveCard(GameObject card)
        {
            content.Remove(card);
            SortChildren();
        }

        private static void SortChildren()
        {
            content.Sort((x, y) => x.GetComponent<DraggableCard>().CardData.ThisCardCode
                .CompareTo(y.GetComponent<DraggableCard>().CardData.ThisCardCode));

            // 자식 순서를 정렬된 리스트 순서로 업데이트
            for (int i = 0; i < content.Count; i++)
            {
                content[i].transform.SetSiblingIndex(i);
            }
        }
    }
}
