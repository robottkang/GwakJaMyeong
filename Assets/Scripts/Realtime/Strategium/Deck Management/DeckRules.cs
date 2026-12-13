using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Card;
using Card.Posture;
using Card.Types;

namespace Strategium
{
    public static class DeckRules
    {
        public const int CardCount = 11;
        public const int CopyLimit = 3;

        private const string prefix = "GJM1/";
        private static readonly HashSet<string> codes = new(Enum.GetNames(typeof(CardData.CardCode))
            .Where(code => code != nameof(CardData.CardCode.OchsAttack)));

        public static bool IsValid(string[] cards)
        {
            return cards != null && cards.Length == CardCount &&
                cards.All(codes.Contains) && cards.GroupBy(code => code).All(group => group.Count() <= CopyLimit);
        }

        public static bool TryName(string input, out string name)
        {
            name = (input ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
            return Regex.IsMatch(name, @"\A[가-힣a-zA-Z0-9 _-]{1,24}\z");
        }

        public static bool Matches(CardData data, bool? attack, PostureType posture)
        {
            if (attack.HasValue && attack.Value != (data.CardType is AttackCard)) return false;
            return posture == PostureType.None || data.CanOpen(posture);
        }

        public static string Encode(string[] cards)
        {
            return IsValid(cards) ? prefix + string.Join("/", cards) : string.Empty;
        }

        public static bool TryDecode(string input, out string[] cards)
        {
            cards = null;
            if (string.IsNullOrEmpty(input) || input.Length > 256) return false;

            string code = input.Trim();
            if (!code.StartsWith(prefix, StringComparison.Ordinal)) return false;

            string[] result = code.Substring(prefix.Length).Split('/');
            if (!IsValid(result)) return false;

            cards = result;
            return true;
        }

        public static string[] StarterDeck => new[]
        {
            nameof(CardData.CardCode.Jonhau), nameof(CardData.CardCode.Jonhau),
            nameof(CardData.CardCode.Shilhau), nameof(CardData.CardCode.Velpuren),
            nameof(CardData.CardCode.Rangote), nameof(CardData.CardCode.Zverkhau),
            nameof(CardData.CardCode.Duhbacel), nameof(CardData.CardCode.Krumphau),
            nameof(CardData.CardCode.Shulschel), nameof(CardData.CardCode.Johnhoot),
            nameof(CardData.CardCode.Boudun)
        };
    }
}
