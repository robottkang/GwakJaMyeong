using System;
using System.Collections.Generic;
using UnityEngine;
using Card.Types;
using Room;
using Card.Posture;

namespace Card
{
    [CreateAssetMenu(fileName = "New CardData", menuName = "Card/CardData")]
    public class CardData : ScriptableObject
    {
        private static readonly Dictionary<CardCode, ICardAction> cardTypes = new()
        {
            { CardCode.Aufschtraechen, new Aufschtraechen() },
            { CardCode.Boudun, new Boudun() },
            { CardCode.Duhbacel, new Duhbacel() },
            { CardCode.Dupliaren, new Dupliaren() },
            { CardCode.Haeng, new Haeng() },
            { CardCode.Johnhoot, new Johnhoot() },
            { CardCode.Jonhau, new Jonhau() },
            { CardCode.Krumphau, new Krumphau() },
            { CardCode.Rangote, new Rangote() },
            { CardCode.Shaitelhau, new Shaitelhau() },
            { CardCode.Shilhau, new Shilhau() },
            { CardCode.Shulschel, new Shulschel() },
            { CardCode.Velpuren, new Velpuren() },
            { CardCode.Zverkhau, new Zverkhau() },
            { CardCode.OchsAttack, new OchsAttack() }
        };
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
        public ICardAction CardType => cardTypes[ThisCardCode];
        public Sprite CardSprite
        {
            get
            {
                if (cardSprite != null)
                {
                    return cardSprite;
                }
                else
                {
                    return AssetDatabase.Instance.CardSprites[ThisCardCode];
                }
            }
        }
        public int Damage => damage;
        public AttackType Attack => attack;
        public AttackType GuardPoint => guardPoint;
        public PostureType RequiredPosture => requiredPosture;
        public PostureType FinishingPosture => finishingPosture;
        public string CardText => cardText;

        public bool CanOpen(PostureType posture)
        {
            return DuelResolver.CanOpen(CardType is AttackCard, requiredPosture, posture);
        }

        public void Open(FieldController target) => cardTypes[cardCode].Open(target, target.OpponentField);
        public void ClashStart(FieldController target) => cardTypes[cardCode].ClashStart(target, target.OpponentField);
        public void Clash(FieldController target) => cardTypes[cardCode].Clash(target, target.OpponentField);
        public void ClashEnd(FieldController target) => cardTypes[cardCode].ClashEnd(target, target.OpponentField);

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

    public interface ICardEffect
    {
        void Execute(PlanCard ownerCard, PlanCard targetCard, FieldController ownerField, FieldController targetField);
    }

    public interface ICardAction : ICardEffect
    {
        void Open(FieldController owner, FieldController opponent);
        void ClashStart(FieldController owner, FieldController opponent);
        void Clash(FieldController owner, FieldController opponent);
        void ClashEnd(FieldController owner, FieldController opponent);
    }
}
