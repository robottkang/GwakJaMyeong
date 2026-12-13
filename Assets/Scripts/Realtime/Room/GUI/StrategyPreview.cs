using Card;
using Swordcraft;
using Card.Posture;
using static Card.CardData;

namespace Room.UI
{
    // 각 합에서 공격과 행동이 성공한다고 가정한다. 선택할 수 있는 자세는 모두 다음 합에 넘긴다.
    public readonly struct StrategyPreview
    {
        public const PostureType All = PostureType.VomTag | PostureType.Pflug | PostureType.Ochs | PostureType.Alber;
        private static readonly PostureType[] postures =
        {
            PostureType.VomTag, PostureType.Pflug, PostureType.Ochs, PostureType.Alber
        };

        public PostureType Opening { get; }
        public PostureType Ending { get; }
        public PostureType CopyPostures { get; }
        public bool CanOpen => Opening != PostureType.None;

        public StrategyPreview(CardData card, PostureType start, CardData previous = null)
        {
            Opening = Ending = CopyPostures = PostureType.None;
            if (card == null)
            {
                Ending = All;
                return;
            }

            // 복수 자세를 한 번에 CanOpen에 넘기면 일부 자세만 허용하는 공격이 누락된다.
            foreach (PostureType posture in postures)
            {
                if (!start.HasFlag(posture) || !card.CanOpen(posture)) continue;

                Opening |= posture;
                CardData effect = card;
                if (card.ThisCardCode == CardCode.Dupliaren && previous != null &&
                    previous.ThisCardCode != CardCode.Dupliaren && previous.CanOpen(posture))
                {
                    effect = previous;
                    CopyPostures |= posture;
                }

                Ending |= GetEnding(effect, posture);
            }

            // 어느 경로로도 공개할 수 없다면 이 카드를 꺾은 뒤의 선택지를 표시한다.
            if (!CanOpen) Ending = AvailablePostures(start, All);
        }

        private static PostureType AvailablePostures(PostureType current, PostureType mask)
        {
            return (PostureType)DeckValidator.AvailablePostures((int)current, (int)mask);
        }

        private static PostureType GetEnding(CardData card, PostureType posture)
        {
            switch (card.ThisCardCode)
            {
                case CardCode.Johnhoot:
                    return PostureType.VomTag;
                case CardCode.Shulschel:
                    return PostureType.Pflug;
                case CardCode.Boudun:
                    return AvailablePostures(posture, All);
                default:
                    PostureType choices = AvailablePostures(posture, card.FinishingPosture);
                    return choices == PostureType.None ? posture : choices;
            }
        }
    }
}
