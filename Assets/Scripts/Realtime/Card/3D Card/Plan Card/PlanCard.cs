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
        private bool pressed, dragging;
        private Vector2 pressPosition;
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
            pressed = dragging = false;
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
            if (UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() != true)
                BeginDrag(Input.mousePosition);
        }

        private void BeginDrag(Vector2 position)
        {
            pressed = CanDrag;
            pressPosition = position;
        }

        private void OnMouseDrag() => Drag(Input.mousePosition);

        private void Drag(Vector2 position)
        {
            if (!pressed || !CanDrag) return;
            int threshold = UnityEngine.EventSystems.EventSystem.current?.pixelDragThreshold ?? 5;
            if (!dragging && Vector2.Distance(pressPosition, position) < Mathf.Max(1, threshold)) return;

            dragging = true;
            if (Physics.Raycast(Camera.main.ScreenPointToRay(position),
                out RaycastHit hit, Mathf.Infinity, LayerMask.GetMask("Board")))
                transform.position = hit.point + Vector3.up;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelDrag();
        }

        public void CancelDrag()
        {
            pressed = false;
            if (!dragging) return;
            dragging = false;
            Rest();
        }

        private void OnMouseUp() => Drop(Input.mousePosition);

        private void Drop(Vector2 position)
        {
            bool moved = dragging;
            CancelDrag();
            if (!moved || !CanDrag) return;
            ((PlayerController)OwnerFieldCtrl).Move(slot, StrategyPlan.UnderPointer(position));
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
