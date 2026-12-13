using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Room
{
    public class CardStackController : MonoBehaviour
    {
#if UNITY_EDITOR
        [EasyButtons.Button] private void DrawTest(int count) => DrawCard(count);
        [EasyButtons.Button] private void StackTest(int count) => StackCard(count);
#endif
        [SerializeField]
        private List<GameObject> cardObjects = new();
        private int lastCardIndex;

        public GameObject[] CardObjects => cardObjects.ToArray();
        public int LastCardIndex => lastCardIndex;
        public UnityEvent OnDrawCard { get; } = new();
        public UnityEvent OnStackCard { get; } = new();

        private void Awake()
        {
            // 아래에서 위로 배치한 카드 중 마지막으로 보이는 카드가 더미 맨 위다.
            lastCardIndex = cardObjects.FindLastIndex(card => card.activeSelf);
        }

        public void SetCount(int count)
        {
            int delta = count - (lastCardIndex + 1);
            if (delta > 0) StackCard(delta);
            else if (delta < 0) DrawCard(-delta);
        }

        public void DrawCard(int count)
        {
            while (count > 0 && lastCardIndex >= 0)
            {
                cardObjects[lastCardIndex].SetActive(false);

                lastCardIndex -= 1;
                count -= 1;

                OnDrawCard.Invoke();
            }
        }

        public void StackCard(int count)
        {
            while (count > 0 && lastCardIndex + 1 < cardObjects.Count)
            {
                lastCardIndex += 1;
                count -= 1;

                cardObjects[lastCardIndex].SetActive(true);

                OnStackCard.Invoke();
            }
        }
    }
}
