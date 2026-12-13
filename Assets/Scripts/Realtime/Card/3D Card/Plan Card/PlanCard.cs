using Card.Posture;
using DG.Tweening;
using Room;
using Swordcraft;
using UnityEngine;

namespace Card
{
    public class PlanCard : MonoBehaviour
    {
        [SerializeField]
        private SpriteRenderer cardSprite, backgroundSprite;
        private StrategyPlan slot;
        private bool onTop;
        private bool dragging;
        private bool CanDrag => OwnerFieldCtrl is PlayerController player && player.CanPlan;

        public FieldController OwnerFieldCtrl { get; private set; }
        public CardDeployment CurrentDeployment { get; private set; }
        public CardData CardData { get; private set; }
        public bool Disabled { get; private set; }
        public bool Invalidated { get; private set; }
        public bool Protected { get; private set; }
        public bool CanTurn { get; private set; }
        public int DamageBuff { get; private set; }
        public int DamageDebuff { get; private set; }
        public int StabBuff { get; private set; }

        public void Initialize(StrategyPlan slot, FieldController owner, bool onTop)
        {
            this.slot = slot;
            this.onTop = onTop;
            OwnerFieldCtrl = owner;
            CurrentDeployment = CardDeployment.Placed;
            Rest();
        }

        private void Rest()
        {
            transform.SetPositionAndRotation(slot.transform.position + Vector3.up * (onTop ? 0.2f : 0.1f),
                slot.transform.rotation * Quaternion.Euler(0, 0, 180));
        }

        private void OnDisable()
        {
            dragging = false;
            transform.DOKill();
        }

        public void Show(CardData data, CardDeployment deployment, DuelField field, int index)
        {
            CardData = data;
            cardSprite.sprite = data == null ? null : data.CardSprite;
            Disabled = field?.disabled[index] ?? false;
            Invalidated = field?.invalidated[index] ?? false;
            Protected = field?.protectedCard[index] ?? false;
            CanTurn = field?.cannotTurn[index] != true;
            DamageBuff = field?.damageBuff[index] ?? 0;
            DamageDebuff = field?.damageDebuff[index] ?? 0;
            StabBuff = field?.stabBuff[index] ?? 0;
            cardSprite.color = backgroundSprite.color = Disabled || Invalidated ? new Color(1f, 0.48f, 0.44f) : Color.white;
            if (CurrentDeployment == deployment) return;

            CurrentDeployment = deployment;
            transform.DOKill();
            if (deployment == CardDeployment.Placed)
            {
                Rest();
                return;
            }

            bool turned = deployment == CardDeployment.Turned;
            bool visible = deployment == CardDeployment.Opened || turned && onTop;
            transform.DOLocalMoveZ(onTop ? 0.95f : 0.5f, 0.35f);
            transform.DOLocalRotate(new Vector3(0f, turned ? 90f : 0f, visible ? 0f : 180f), 0.35f);
        }

        public bool CanOpen(PostureType posture) => CardData != null && CardData.CanOpen(posture);

        private void OnMouseDown()
        {
            dragging = CanDrag && UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() != true;
        }

        private void OnMouseDrag()
        {
            if (dragging && CanDrag && Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition),
                out RaycastHit hit, Mathf.Infinity, LayerMask.GetMask("Board")))
                transform.position = hit.point + Vector3.up;
        }

        public void CancelDrag()
        {
            if (!dragging) return;
            dragging = false;
            Rest();
        }

        private void OnMouseUp()
        {
            if (!dragging) return;
            dragging = false;
            Rest();
            if (!CanDrag) return;
            ((PlayerController)OwnerFieldCtrl).Move(slot, StrategyPlan.UnderPointer(Input.mousePosition));
        }
    }

    public enum CardDeployment
    {
        Placed,
        Opened,
        Turned,
        Disabled,
    }
}
