using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strategium
{
    [RequireComponent(typeof(ScrollRect))]
    public class CardTableScroll : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IScrollHandler
    {
        [SerializeField]
        private Button previous, next;

        [SerializeField, Min(0f)] private float slideDuration = 0.22f;

        private ScrollRect scroll;
        private GridLayoutGroup grid;
        private int startColumn, targetColumn;
        private Tween slide;

        private float Step => grid.cellSize.x + grid.spacing.x;
        private float Range => Mathf.Max(0f, scroll.content.rect.width - scroll.viewport.rect.width);
        private int Column => Mathf.RoundToInt(-scroll.content.anchoredPosition.x / Step);

        private void Awake()
        {
            scroll = GetComponent<ScrollRect>();
            grid = scroll.content.GetComponent<GridLayoutGroup>();
            previous.onClick.AddListener(() => Move(-1));
            next.onClick.AddListener(() => Move(1));
            scroll.onValueChanged.AddListener(_ => RefreshButtons());
        }

        private void Start()
        {
            ResetPosition();
        }

        private void OnDisable()
        {
            slide?.Kill(true);
        }

        public void ResetPosition()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            SetColumn(0);
        }

        private void Move(int direction)
        {
            // 연속으로 누르면 이동 중인 위치가 아닌 목표 열에서 한 칸 더 이동한다.
            int column = slide == null ? Column : targetColumn;
            SetColumn(column + direction, true);
        }

        private void SetColumn(int column, bool animate = false)
        {
            slide?.Kill();
            scroll.StopMovement();
            float offset = Mathf.Clamp(column * Step, 0f, Range);
            targetColumn = Mathf.RoundToInt(offset / Step);
            if (animate && slideDuration > 0f)
            {
                slide = scroll.content.DOAnchorPosX(-offset, slideDuration)
                    .SetEase(Ease.OutCubic).SetUpdate(true).OnKill(() => slide = null);
            }
            else
            {
                Vector2 position = scroll.content.anchoredPosition;
                position.x = -offset;
                scroll.content.anchoredPosition = position;
            }
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            float offset = slide == null ? -scroll.content.anchoredPosition.x : targetColumn * Step;
            previous.interactable = offset > 0.5f;
            next.interactable = offset < Range - 0.5f;
        }

        public void OnScroll(PointerEventData eventData)
        {
            slide?.Kill();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            slide?.Kill();
            startColumn = Column;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            // 드래그 중에는 ScrollRect를 따라가고 손을 놓으면 한 열 단위로 맞춘다.
            float delta = eventData.pressPosition.x - eventData.position.x;
            int direction = Mathf.Abs(delta) < EventSystem.current.pixelDragThreshold ? 0 : (int)Mathf.Sign(delta);
            SetColumn(startColumn + direction);
        }
    }
}
