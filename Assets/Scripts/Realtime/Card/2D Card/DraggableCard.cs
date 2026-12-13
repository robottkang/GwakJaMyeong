using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Card
{
    public class DraggableCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField]
        private CardData cardData;
        protected Vector3 offset;
        private Vector3 prevPosition;
        private Transform originParent;

        protected Image image;

        public CardData CardData
        {
            get => cardData;
            set
            {
                cardData = value;
                if (value != null) image.sprite = cardData.CardSprite;
                else Debug.LogWarning("null is invalid for cardInfo");
            }
        }
        protected Vector3 PrevPosition => prevPosition;
        protected Transform OriginParent => originParent;
        protected virtual Transform DragParent => GetComponentInParent<Canvas>().transform;

        protected virtual void Awake()
        {
            image = GetComponent<Image>();
        }

        protected virtual void Start()
        {
            originParent = transform.parent;
            image.sprite = cardData.CardSprite;
        }

        public virtual void OnBeginDrag(PointerEventData eventData)
        {
            image.raycastTarget = false;
            transform.SetParent(DragParent);

            prevPosition = transform.position;
            offset = transform.position - (Vector3)eventData.pressPosition;
            offset.z = 0f;
        }

        public virtual void OnDrag(PointerEventData eventData)
        {
            transform.position = (Vector3)eventData.position + offset;
        }

        public virtual void OnEndDrag(PointerEventData eventData)
        {
            image.raycastTarget = true;
        }
    }
}
