using System;
using System.Text;
using System.Text.RegularExpressions;
using Card;
using Card.Posture;
using Swordcraft;

namespace Strategium
{
    public static class DeckRules
    {
        public const int CardCount = DeckValidator.Count;
        public const int CopyLimit = DeckValidator.CopyLimit;

        private const string prefix = "GJM1/";
        public static bool IsValid(string[] cards) => DeckValidator.IsValid(cards);

        public static bool TryName(string input, out string name)
        {
            name = (input ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
            return Regex.IsMatch(name, @"\A[가-힣a-zA-Z0-9 _-]{1,24}\z");
        }

        public static bool Matches(CardData data, bool? attack, PostureType posture)
        {
            if (attack.HasValue && attack.Value != data.IsAttack) return false;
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

        public static string[] StarterDeck => DeckValidator.StarterDeck;
    }
}
