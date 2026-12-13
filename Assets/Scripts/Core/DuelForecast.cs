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
