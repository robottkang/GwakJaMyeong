using System;
using System.Collections.Generic;
using System.Linq;
using static Swordcraft.DuelEngine;

namespace Swordcraft
{
    public interface IPlayerAgent
    {
        DuelCommand Choose(DuelSnapshot state);
    }

    public sealed class BotPlayerAgent : IPlayerAgent
    {
        private readonly Dictionary<string, CardDefinition> catalog;
        private readonly int difficulty;
        private readonly Random random;

        public BotPlayerAgent(CardDefinition[] definitions, int difficulty, int seed)
        {
            if (difficulty < 0 || difficulty > 2) throw new ArgumentOutOfRangeException(nameof(difficulty));
            this.difficulty = difficulty;
            catalog = DeckValidator.ReadCatalog(definitions);
            random = new Random(seed);
        }

        // 서버의 실제 덱이나 상대 손패는 받지 않는다. 입력 권한과 판정은 DuelEngine에서 다시 확인한다.
        public DuelCommand Choose(DuelSnapshot state)
        {
            DuelCommand choice = new() { type = state.request, requestId = state.requestId };
            switch (state.request)
            {
                case "Posture":
                    choice.posture = SelectPosture(state);
                    break;
                case "Plan":
                    choice.cards = SelectPlan(state);
                    break;
                case "Deploy":
                    choice.type = ShouldOpen(state) ? "Open" : "Turn";
                    break;
                default:
                    return null;
            }
            return choice;
        }

        private bool ShouldOpen(DuelSnapshot state)
        {
            if (!state.canOpen) return false;
            if (!state.canTurn) return true;
            if (difficulty == 0) return random.Next(2) == 0;

            string code = state.self.originals[state.slot];
            CardDefinition card = catalog[code];
            if (code == "Dupliaren")
            {
                if (state.slot == 0) return false;
                CardDefinition previous = catalog[state.self.originals[state.slot - 1]];
                return previous.code != code && DeckValidator.CanOpen(previous, state.self.posture);
            }

            string other = state.opponent.plans[state.slot];
            // 두 플레이어 모두 방어 위주로 구상한 경우 선공이 꺾기로 공격을 시도한다.
            if (state.first == state.seat && state.slot == 0 &&
                state.self.originals.All(original => catalog[original].attack == 0)) return false;
            if (other == "OchsAttack") return code == "Boudun" || code == "Krumphau" || card.attack != 0;
            if (other != "" && card.attack != 0 && !state.self.protectedCard[state.slot])
            {
                CardDefinition lead = catalog[other];
                if (code == "Duhbacel" || code == "Velpuren") return true;
                if ((lead.guardPoint & card.attack) != 0 || other == "Zverkhau" && state.self.posture == VomTag)
                    return false;
            }
            return true;
        }

        private int SelectPosture(DuelSnapshot state)
        {
            int best = 0;
            double high = double.MinValue;
            for (int posture = VomTag; posture <= Alber; posture <<= 1)
            {
                if ((posture & state.postures) == 0) continue;
                double score = random.NextDouble();
                if (difficulty > 0)
                {
                    if (state.reason == "Turn" && posture == Ochs) score += 9;
                    if (posture == Pflug) score += state.self.hp <= 3 ? 5 : 1;
                    if (state.phase == "Duel" && state.slot < 2)
                    {
                        CardDefinition next = catalog[state.self.originals[state.slot + 1]];
                        if (DeckValidator.CanOpen(next, posture)) score += next.damage * 2;
                    }
                    else
                    {
                        foreach (string code in state.hand)
                        {
                            CardDefinition item = catalog[code];
                            if (DeckValidator.CanOpen(item, posture)) score += item.damage;
                        }
                    }
                }

                if (score <= high) continue;
                best = posture;
                high = score;
            }
            return best;
        }

        private int[] SelectPlan(DuelSnapshot state)
        {
            if (difficulty == 0)
            {
                List<int> indices = Enumerable.Range(0, state.hand.Length).ToList();
                for (int i = 0; i < 3; i++)
                {
                    int index = random.Next(i, indices.Count);
                    (indices[i], indices[index]) = (indices[index], indices[i]);
                }
                return indices.Take(3).ToArray();
            }

            CardDefinition[] hand = state.hand.Select(code => catalog[code]).ToArray();
            CardDefinition[][] replies = difficulty == 2 ? EstimateReplies(state) : null;
            double high = double.MinValue;
            int[] best = null;
            for (int i = 0; i < hand.Length; i++)
            for (int j = 0; j < hand.Length; j++)
            for (int k = 0; k < hand.Length; k++)
            {
                if (i == j || j == k || i == k) continue;

                CardDefinition[] plan = { hand[i], hand[j], hand[k] };
                double score = EvaluatePlan(plan, state.self.posture) + random.NextDouble();
                if (replies != null)
                {
                    foreach (var reply in replies)
                        score += Forecast(catalog, state, plan, reply);
                }

                if (score <= high) continue;
                best = new[] { i, j, k };
                high = score;
            }
            return best;
        }

        private static int EvaluatePlan(CardDefinition[] plan, int posture)
        {
            int score = 0;
            for (int i = 0; i < plan.Length; i++)
            {
                CardDefinition card = plan[i];
                if (card.code == "Dupliaren" && i > 0) card = plan[i - 1];
                if (card.code == "Dupliaren" || !DeckValidator.CanOpen(card, posture))
                {
                    posture = Ochs;
                    continue;
                }

                score += card.damage * (4 - i) + (card.guardPoint != 0 ? 2 : 0);
                if (card.code == "Johnhoot") posture = VomTag;
                if (card.code == "Shulschel")
                {
                    posture = Pflug;
                    if (i < 2 && plan[i + 1].attack == 4) score += 7;
                }
                int options = DeckValidator.AvailablePostures(posture, card.finishingPosture);
                if (options == 0) continue;
                int aligned = i < 2 ? options & plan[i + 1].requiredPosture : 0;
                if (aligned != 0) options = aligned;
                posture = options & -options;
            }
            return score;
        }

        // 공개 사용패에서 세 장을 확인한 종류는 제외한다. 모든 후보에 동일한 가상 대응을 적용한다.
        private CardDefinition[][] EstimateReplies(DuelSnapshot state)
        {
            List<CardDefinition> pool = new();
            foreach (CardDefinition card in catalog.Values.OrderBy(item => item.code, StringComparer.Ordinal))
            {
                if (card.code == "OchsAttack") continue;
                int discarded = state.opponent.discards.Count(code => code == card.code);
                for (int i = discarded; i < DeckValidator.CopyLimit; i++)
                    pool.Add(card);
            }

            CardDefinition[][] replies = new CardDefinition[4][];
            for (int j = 0; j < replies.Length; j++)
            {
                List<CardDefinition> available = new(pool);
                CardDefinition[] reply = new CardDefinition[3];
                for (int i = 0; i < reply.Length; i++)
                {
                    int index = random.Next(available.Count);
                    if (i == 0)
                    {
                        for (int attempt = 0; attempt < available.Count; attempt++)
                        {
                            if (DeckValidator.CanOpen(available[index], state.opponent.posture)) break;
                            index = (index + 1) % available.Count;
                        }
                    }
                    reply[i] = available[index];
                    available.RemoveAt(index);
                }
                replies[j] = reply;
            }
            return replies;
        }
    }
}
