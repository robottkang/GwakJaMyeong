using System;
using System.Collections.Generic;

namespace Swordcraft
{
    public static class DeckValidator
    {
        public const int Count = 11;
        public const int CopyLimit = 3;

        private static readonly HashSet<string> playable = new(StringComparer.Ordinal)
        {
            "Duhbacel", "Dupliaren", "Rangote", "Velpuren", "Boudun", "Shaitelhau", "Shilhau",
            "Shulschel", "Aufschtraechen", "Jonhau", "Johnhoot", "Zverkhau", "Krumphau", "Haeng"
        };

        public static string[] StarterDeck => new[]
        {
            "Jonhau", "Jonhau", "Shilhau", "Velpuren", "Rangote", "Zverkhau", "Duhbacel",
            "Krumphau", "Shulschel", "Johnhoot", "Boudun"
        };

        public static bool IsValid(string[] deck)
        {
            if (deck == null || deck.Length != Count) return false;

            Dictionary<string, int> copies = new();
            foreach (string code in deck)
            {
                if (!playable.Contains(code)) return false;
                copies.TryGetValue(code, out int previous);
                if (previous >= CopyLimit) return false;
                copies[code] = previous + 1;
            }
            return true;
        }

        public static bool CanOpen(CardDefinition definition, int posture)
        {
            return definition != null && definition.code != "OchsAttack" &&
                (definition.attack == 0 || (posture & definition.requiredPosture) != 0);
        }

        public static int AvailablePostures(int current, int choices)
        {
            const int all = DuelEngine.VomTag | DuelEngine.Pflug | DuelEngine.Ochs | DuelEngine.Alber;
            return choices & (current == DuelEngine.Pflug ? all & ~DuelEngine.Pflug : all);
        }

        // 대전 도중 카탈로그가 변경되더라도 해당 대전을 시작할 때의 수치를 유지한다.
        public static Dictionary<string, CardDefinition> ReadCatalog(CardDefinition[] definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            Dictionary<string, CardDefinition> catalog = new();
            foreach (CardDefinition card in definitions)
            {
                if (card == null || (!playable.Contains(card.code) && card.code != "OchsAttack"))
                    throw new ArgumentException("Unknown card definition.", nameof(definitions));

                catalog.Add(card.code, new CardDefinition
                {
                    code = card.code,
                    name = card.name,
                    cardText = card.cardText,
                    damage = card.damage,
                    attack = card.attack,
                    guardPoint = card.guardPoint,
                    requiredPosture = card.requiredPosture,
                    finishingPosture = card.finishingPosture
                });
            }

            if (catalog.Count != playable.Count + 1)
                throw new ArgumentException("Incomplete card catalog.", nameof(definitions));

            return catalog;
        }
    }
}
