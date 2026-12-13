using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Room.UI
{
    public class CardsConfirmButton : MonoBehaviour
    {
        private static readonly Color surface = new Color32(30, 101, 95, 255);
        private PlayerController player;
        private CanvasGroup group;
        private Image image;

        public void Initialize(PlayerController player)
        {
            this.player = player;
            group = GetComponent<CanvasGroup>();
            image = GetComponent<Image>();
            GetComponentInChildren<TMPro.TMP_Text>().color = Color.white;
            gameObject.SetActive(false);
        }

        public void Show(bool visible)
        {
            if (gameObject.activeSelf == visible) return;
            group.DOKill();
            image.DOKill();
            image.color = surface;
            gameObject.SetActive(visible);
            if (!visible) return;
            group.alpha = 0f;
            group.DOFade(1f, 0.25f);
        }

        public void TrySendPlanCards()
        {
            if (!player.CanPlan || player.Confirm()) return;
            image.DOKill();
            image.DOColor(Color.red, 0.15f).OnComplete(() => image.DOColor(surface, 0.35f));
        }
    }
}
