using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Room.UI
{
    public class CardsConfirmButton : MonoBehaviour
    {
        private Image image;
        private CanvasGroup canvasGroup;
        private Vector3 originPosition;

        private void Awake()
        {
            gameObject.SetActive(false);
            image = GetComponent<Image>();
            (canvasGroup = GetComponent<CanvasGroup>()).alpha = 0f;

            PhaseEventBus.Subscribe(Phase.GameOver, () => gameObject.SetActive(false));
            PhaseEventBus.Subscribe(Phase.StrategyPlan, () =>
            {
                gameObject.SetActive(true);
                canvasGroup.DOFade(1f, 0.5f);
            });
        }

        private void Start()
        {
            originPosition = transform.position;
        }

        public void TrySendPlanCards()
        {
            if (PlayerController.Instance.IsReadyPlanCard) return;

            for (int i = 0; i < PlayerController.Instance.StrategyPlans.Length; i++)
            {
                if (PlayerController.Instance.GetCard(i) == null)
                {
                    transform.position = originPosition;
                    transform.DOShakePosition(0.4f, 3f, 10, 90f, false, true);
                    image.DOColor(Color.red, 0.2f)
                        .OnComplete(() => image.DOColor(Color.white, 0.5f));
                    return;
                }
            }

            if (!PlayerController.Instance.SendPlanCards()) return;

            canvasGroup.DOFade(0f, 0.5f)
                .OnComplete(() => gameObject.SetActive(false));
        }
    }
}
