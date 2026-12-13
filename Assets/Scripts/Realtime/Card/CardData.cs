using System;
using Swordcraft;
using UnityEngine;
using Card.Posture;

namespace Card
{
    [CreateAssetMenu(fileName = "New CardData", menuName = "Card/CardData")]
    public class CardData : ScriptableObject
    {
        [SerializeField]
        protected CardCode cardCode;
        [SerializeField]
        protected Sprite cardSprite;

        [SerializeField]
        protected AttackType attack;
        [SerializeField]
        protected AttackType guardPoint;
        [SerializeField]
        protected int damage;
        [SerializeField]
        protected PostureType requiredPosture = (PostureType)(-1);
        [SerializeField]
        protected PostureType finishingPosture;
        [SerializeField, TextArea]
        private string cardText;

        public CardCode ThisCardCode => cardCode;
        public string DisplayName => cardCode == CardCode.OchsAttack ? "공격 옥스" : name;
        public bool IsAttack => attack != AttackType.None || cardCode == CardCode.OchsAttack;
        public Sprite CardSprite => cardSprite;
        public int Damage => damage;
        public AttackType Attack => attack;
        public AttackType GuardPoint => guardPoint;
        public PostureType RequiredPosture => requiredPosture;
        public PostureType FinishingPosture => finishingPosture;
        public string CardText => cardText;

        public CardDefinition Definition => new()
        {
            code = cardCode.ToString(),
            name = name,
            cardText = cardText,
            damage = damage,
            attack = (int)attack,
            guardPoint = (int)guardPoint,
            requiredPosture = (int)requiredPosture,
            finishingPosture = (int)finishingPosture
        };

        public bool CanOpen(PostureType posture)
        {
            return DeckValidator.CanOpen(Definition, (int)posture);
        }

        [Flags, Serializable]
        public enum AttackType
        {
            None = 0,
            /// <summary>
            /// 내려베기
            /// </summary>
            DownwardCut = 1,
            /// <summary>
            /// 올려베기
            /// </summary>
            UpwardCut = 2,
            /// <summary>
            /// 찌르기
            /// </summary>
            Stab = 4,
            /// <summary>
            /// 횡베기
            /// </summary>
            HorizontalCut = 8,
        }

        [Serializable]
        public enum CardCode
        {
            Duhbacel,
            Dupliaren,
            Rangote,
            Velpuren,
            Boudun,
            Shaitelhau,
            Shilhau,
            Shulschel,
            Aufschtraechen,
            Jonhau,
            Johnhoot,
            Zverkhau,
            Krumphau,
            Haeng,
            OchsAttack,
        }
    }
}
