using Card;
using TMPro;
using UnityEngine;

namespace Strategium
{
#if UNITY_EDITOR
    [ExecuteAlways]
#endif
    public class CardGenerator : MonoBehaviour
    {
        [SerializeField]
        private CardData cardData;
        [SerializeField]
        private GameObject card;
        [SerializeField]
        private TMP_Text counter;

        public CardData CardData => cardData;

        public void GenerateCopies()
        {
            // 씬에 배치된 첫 장을 기준으로 나머지 복사본만 생성한다.
            for (int i = 1; i < DeckRules.CopyLimit; i++)
                Instantiate(card, transform).transform.SetAsFirstSibling();
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (Application.IsPlaying(gameObject) || card == null) return;

            // 원본 프리팹을 수정하지 않고 CardData의 이미지를 에디터에서도 표시한다.
            if (card.transform.parent != transform) return;
            var image = card.GetComponent<UnityEngine.UI.Image>();
            Sprite sprite = cardData != null ? cardData.CardSprite : null;
            if (image.overrideSprite != sprite) image.overrideSprite = sprite;
        }
#endif

        public void ShowCount(int copies, Color color)
        {
            counter.text = $"{copies}/{DeckRules.CopyLimit}";
            counter.color = color;
        }
    }
}
