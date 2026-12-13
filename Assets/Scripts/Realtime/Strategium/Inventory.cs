using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using Card;

namespace Strategium
{
    public class Inventory : MonoBehaviour, IDropHandler
    {
        [SerializeField] private Transform dragLayer;

        public Transform DragLayer => dragLayer;
        private readonly List<GameObject> content = new();
        public GameObject[] Content => content.ToArray();
        public List<CardData> Cards => content.Select(obj => obj.GetComponent<DeckBuildingCard>().CardData).ToList();
        public string[] Codes => Cards.Select(card => card.ThisCardCode.ToString()).ToArray();
        public event Action OnChanged;

        private DeckBuildingCard[] availableCards;

        private void Start()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            foreach (var slot in canvas.GetComponentsInChildren<CardGenerator>(true))
                slot.GenerateCopies();

            availableCards = canvas.GetComponentsInChildren<DeckBuildingCard>(true);
            foreach (var card in availableCards) card.Initialize(this);

            ServerConnector connector = FindObjectOfType<ServerConnector>();
            connector.Initialize(this);
            DeckManager manager = FindObjectOfType<DeckManager>(true);
            if (manager != null) manager.Initialize(this, connector);
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag != null && eventData.pointerDrag.TryGetComponent(out DeckBuildingCard card))
                AddCard(card);
        }

        public void AddCard(DeckBuildingCard card)
        {
            if (card == null || card.CardData == null || card.CardData.ThisCardCode == CardData.CardCode.OchsAttack) return;
            if (!content.Contains(card.gameObject))
            {
                if (content.Count >= DeckRules.CardCount ||
                    Cards.Count(data => data.ThisCardCode == card.CardData.ThisCardCode) >= DeckRules.CopyLimit) return;

                content.Add(card.gameObject);
            }

            PlaceCard(card);
            SortChildren();
            OnChanged?.Invoke();
        }

        private void PlaceCard(DeckBuildingCard card)
        {
            card.transform.SetParent(transform, false);
            card.addedToInventory = true;
        }

        public void RemoveCard(GameObject card)
        {
            if (content.Remove(card)) OnChanged?.Invoke();
        }

        public void Clear() => ReplaceCards(Array.Empty<DeckBuildingCard>());

        private void ReplaceCards(IEnumerable<DeckBuildingCard> cards)
        {
            GameObject[] previous = Content;
            content.Clear();
            foreach (GameObject obj in previous)
                obj.GetComponent<DeckBuildingCard>().ReturnToTable();

            foreach (var card in cards)
            {
                content.Add(card.gameObject);
                PlaceCard(card);
            }

            SortChildren();
            OnChanged?.Invoke();
        }

        public bool TryLoad(string[] codes)
        {
            if (!DeckRules.IsValid(codes)) return false;

            // 필터로 가려진 카드도 포함해 실물을 모두 찾은 뒤에만 현재 덱을 교체한다.
            List<DeckBuildingCard> selected = new();
            foreach (string code in codes)
            {
                DeckBuildingCard card = Array.Find(availableCards, candidate => candidate != null &&
                    candidate.CardData.ThisCardCode.ToString() == code && !selected.Contains(candidate));
                if (card == null) return false;
                selected.Add(card);
            }

            ReplaceCards(selected);
            return true;
        }

        private void SortChildren()
        {
            content.Sort((x, y) => x.GetComponent<DraggableCard>().CardData.ThisCardCode
                .CompareTo(y.GetComponent<DraggableCard>().CardData.ThisCardCode));

            for (int i = 0; i < content.Count; i++)
                content[i].transform.SetSiblingIndex(i);
        }
    }
}
