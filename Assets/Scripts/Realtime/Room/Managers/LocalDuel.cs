using Swordcraft;

namespace Room
{
    public sealed class LocalDuel
    {
        private readonly DuelEngine engine;
        private readonly BotPlayerAgent bot;

        public LocalDuel(CardDefinition[] cards, string[] deck, int difficulty, int seed)
        {
            engine = new(cards, deck, DeckValidator.StarterDeck, seed);
            bot = new(cards, difficulty, seed ^ 4711);
        }

        public DuelSnapshot View() => engine.View(1);

        public bool Submit(DuelCommand command) => engine.TryApply(1, command);

        // 봇에도 상대의 손패나 덱 순서를 제외한 자기 좌석의 정보만 전달한다.
        public bool PlayBot()
        {
            DuelSnapshot state = engine.View(2);
            if (string.IsNullOrEmpty(state.request)) return false;
            if (!engine.TryApply(2, bot.Choose(state)))
                throw new System.InvalidOperationException("Invalid bot choice.");
            return true;
        }
    }
}
