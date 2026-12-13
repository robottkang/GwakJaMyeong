using System;
using System.Collections.Generic;

namespace Swordcraft
{
    public sealed partial class DuelEngine
    {
        // 어려움 봇은 공개된 체력·자세와 가상의 구상만으로 독립된 한 턴을 실행한다.
        private DuelEngine(Dictionary<string, CardDefinition> definitions, DuelSnapshot state,
            CardDefinition[] plan, CardDefinition[] reply)
        {
            catalog = definitions;
            random = new Random(0);
            player1 = ForecastField(1, state.self, plan);
            player2 = ForecastField(2, state.opponent, reply);
            player1.other = player2;
            player2.other = player1;
            first = state.first == state.seat ? player1 : player2;
            turnLeader = first;
            BeginClash();
            Advance();
        }

        private static Field ForecastField(int seat, DuelField state, CardDefinition[] plan)
        {
            Field field = new(seat, new List<CardDefinition>()) { hp = state.hp, posture = state.posture };
            for (int i = 0; i < slotCount; i++) field.plans[i] = new Plan(plan[i]);
            return field;
        }

        // 후공은 이미 전개한 상대 카드와 공개된 효과만으로 이번 합의 피해를 계산할 수 있다.
        private DuelEngine(Dictionary<string, CardDefinition> definitions, DuelSnapshot state)
        {
            catalog = definitions;
            slot = state.slot;
            player1 = ReplyField(1, state.self);
            player2 = ReplyField(2, state.opponent);
            player1.other = player2;
            player2.other = player1;
        }

        private Field ReplyField(int seat, DuelField view)
        {
            Field field = new(seat, new List<CardDefinition>()) { hp = view.hp, posture = view.posture };
            // 내 이전 원본은 듀플리에렌, 다음 카드는 슐뤼셀의 공개 효과에 필요하다.
            if (seat == 1)
            {
                if (slot > 0) field.plans[slot - 1] = new Plan(catalog[view.originals[slot - 1]]);
                if (slot + 1 < slotCount) field.plans[slot + 1] = new Plan(catalog[view.originals[slot + 1]]);
            }

            // 가려진 원본을 추측하지 않는다. 공개되지 않은 꺾기나 비활성 카드는 공격하지 않는다.
            string code = view.plans[slot];
            field.plans[slot] = new Plan(string.IsNullOrEmpty(code) ? new CardDefinition() : catalog[code])
            {
                deployment = view.deployments[slot],
                disabled = view.disabled[slot],
                invalidated = view.invalidated[slot],
                protectedCard = view.protectedCard[slot],
                damageBuff = view.damageBuff[slot],
                damageDebuff = view.damageDebuff[slot],
                stabBuff = view.stabBuff[slot]
            };
            return field;
        }

        internal static int ForecastReply(Dictionary<string, CardDefinition> catalog, DuelSnapshot state, int posture)
        {
            DuelEngine trial = new(catalog, state);
            if (posture == 0) trial.Open(trial.player1);
            else
            {
                trial.Turn(trial.player1);
                trial.ApplyPosture(trial.player1, posture);
            }

            trial.ClashStart(trial.player2);
            trial.DealDamage(trial.player2);
            if (trial.winner == 0) trial.DealDamage(trial.player1);
            return trial.winner == 1 ? 1 : trial.winner == 2 ? -1 : 0;
        }

        internal static int Forecast(Dictionary<string, CardDefinition> catalog, DuelSnapshot state,
            CardDefinition[] plan, CardDefinition[] reply)
        {
            DuelEngine trial = new(catalog, state, plan, reply);
            while (trial.phase == "Duel")
            {
                Field field = trial.player1.request == null ? trial.player2 : trial.player1;
                Request request = field.request;
                DuelCommand choice = new() { type = "Open", requestId = request.id };
                if (request.type == "Posture")
                {
                    choice.type = "Posture";
                    int options = request.postures;
                    if (request.reason == "Turn") options &= Ochs;
                    else if (trial.slot + 1 < slotCount)
                    {
                        int aligned = options & field.plans[trial.slot + 1].card.requiredPosture;
                        if (aligned != 0) options = aligned;
                    }
                    choice.posture = options & -options;
                }
                if (!trial.TryApply(field.seat, choice)) throw new InvalidOperationException("Invalid forecast input.");
            }

            if (trial.winner != 0) return trial.winner == 1 ? 100 : -100;
            return (state.opponent.hp - trial.player2.hp) * 3 - (state.self.hp - trial.player1.hp) * 4;
        }
    }
}
