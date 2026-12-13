using Card;
using Card.Posture;
using UnityEngine;
using DG.Tweening;

namespace Room
{
    public abstract class PostureController : MonoBehaviour
    {
        [Header("- References")]
        [SerializeField]
        protected PostureCard postureCard;
        [SerializeField]
        [UnityEngine.Serialization.FormerlySerializedAs("ochs_attack")]
        protected Card.CardData ochsAttack;
        protected PostureType prevPosture = PostureType.None;
        [SerializeField, ReadOnly()]
        protected bool isPostureChanging = false;

        public PostureCard PostureCard => postureCard;
        public PostureType CurrentPosture => postureCard.CurrentPosture;
        public bool IsPostureChanging => isPostureChanging;

        protected abstract FieldController Owner { get; }
        private const PostureType allPostures = PostureType.VomTag | PostureType.Pflug | PostureType.Ochs | PostureType.Alber;
        private PostureType availablePostures;
        private bool isTurning;

        public void SelectTurnPosture()
        {
            isTurning = true;
            SelectPosture();
        }

        public void SelectPosture(PostureType availablePosture = allPostures)
        {
            availablePostures = availablePosture & allPostures;
            if (CurrentPosture == PostureType.Pflug)
                availablePostures &= ~PostureType.Pflug;

            isPostureChanging = availablePostures != PostureType.None;
            if (CanChoose(availablePostures))
                ChangePosture(availablePostures);
            else
                UpdatePostureInfos();
        }

        public bool CanChoose(PostureType posture)
        {
            return isPostureChanging && availablePostures.HasFlag(posture) &&
                (posture == PostureType.VomTag || posture == PostureType.Pflug ||
                 posture == PostureType.Ochs || posture == PostureType.Alber);
        }

        public void ChangePosture(PostureType posture)
        {
            prevPosture = CurrentPosture;
            postureCard.CurrentPosture = posture;
            if (isTurning && posture == PostureType.Ochs)
                PlaceOchsAttack(Owner);

            CancelSelection();
        }

        public void CancelSelection()
        {
            isTurning = false;
            isPostureChanging = false;
            UpdatePostureInfos();
        }

        public void UndoPosture()
        {
            if (prevPosture != PostureType.None)
                ChangePosture(prevPosture);
        }

        protected virtual void UpdatePostureInfos() { }

        protected void PlaceOchsAttack(FieldController targetField)
        {
            PlanCard ochsCard = ObjectPool.GetObject("Card Pool").GetComponent<PlanCard>();
            ochsCard.Initialize(ochsAttack, targetField);
            ochsCard.CanInvalidate = targetField.CurrentCard.CanInvalidate;
            ochsCard.DamageBuff = targetField.CurrentCard.DamageBuff;
            ochsCard.DamageDebuff = targetField.CurrentCard.DamageDebuff;
            ochsCard.StabBuff = targetField.CurrentCard.StabBuff;
            targetField.PlaceCard(ochsCard.gameObject);
            ochsCard.CurrentDeployment = CardDeployment.Turned;

            ochsCard.transform.DOKill();
            ochsCard.transform.DOLocalMoveZ(0.5f, 0.5f);
            ochsCard.transform.DOLocalRotate(new Vector3(0f, 90f, 0f), 0.5f);
        }
    }
}
