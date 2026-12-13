using Card;
using System;
using System.Security.Cryptography;
using System.Text;

namespace Room
{
    [Serializable]
    public class CardProof
    {
        public CardData.CardCode code;
        public string salt;
    }

    [Serializable]
    public class CardPlay
    {
        public CardDeployment deployment;
        public CardProof[] proofs = Array.Empty<CardProof>();
    }

    public sealed class PlanCommitment
    {
        private const int saltSize = 16;
        private const int hashSize = 32;
        private readonly CardProof[] proofs;
        private readonly string[] hashes;

        public string[] Hashes => (string[])hashes.Clone();

        public PlanCommitment(int turn, CardData.CardCode[] codes)
        {
            if (turn < 1) throw new ArgumentOutOfRangeException(nameof(turn));
            if (codes == null || codes.Length == 0) throw new ArgumentException(nameof(codes));

            proofs = new CardProof[codes.Length];
            hashes = new string[codes.Length];
            using var random = RandomNumberGenerator.Create();
            byte[] salt = new byte[saltSize];
            for (int i = 0; i < codes.Length; i++)
            {
                if (!IsDeckCard(codes[i])) throw new ArgumentOutOfRangeException(nameof(codes));

                random.GetBytes(salt);
                proofs[i] = new CardProof { code = codes[i], salt = Convert.ToBase64String(salt) };
                hashes[i] = CalculateHash(turn, i, proofs[i]);
            }
        }

        public CardProof Reveal(int slot)
        {
            CardProof proof = proofs[slot];
            return new CardProof { code = proof.code, salt = proof.salt };
        }

        public CardPlay CreatePlay(int slot, CardDeployment deployment, bool copied)
        {
            CardPlay play = new() { deployment = deployment };
            if (deployment == CardDeployment.Opened)
            {
                CardProof proof = Reveal(slot);
                if (copied && proof.code == CardData.CardCode.Dupliaren && slot > 0)
                    play.proofs = new[] { proof, Reveal(slot - 1) };
                else
                    play.proofs = new[] { proof };
            }

            return play;
        }

        public static bool Verify(string hash, int turn, int slot, CardProof proof)
        {
            if (turn < 1 || slot < 0 || proof == null || !IsDeckCard(proof.code)) return false;
            if (!IsBase64(proof.salt, saltSize)) return false;

            return hash == CalculateHash(turn, slot, proof);
        }

        public static bool IsValid(string[] hashes, int count)
        {
            if (count < 1 || hashes == null || hashes.Length != count) return false;

            foreach (string hash in hashes)
            {
                if (!IsBase64(hash, hashSize)) return false;
            }
            return true;
        }

        private static bool IsDeckCard(CardData.CardCode code)
        {
            return code != CardData.CardCode.OchsAttack && Enum.IsDefined(typeof(CardData.CardCode), code);
        }

        private static bool IsBase64(string value, int size)
        {
            if (value == null || value.Length != (size + 2) / 3 * 4) return false;

            byte[] bytes = new byte[size];
            return Convert.TryFromBase64String(value, bytes, out int written) &&
                written == size && Convert.ToBase64String(bytes) == value;
        }

        private static string CalculateHash(int turn, int slot, CardProof proof)
        {
            string data = FormattableString.Invariant($"{turn}:{slot}:{(int)proof.code}:{proof.salt}");
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(data)));
        }
    }
}
