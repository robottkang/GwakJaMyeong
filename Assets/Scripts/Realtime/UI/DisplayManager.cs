using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UI
{
    public class DisplayManager : SingletonMonoBehaviour<DisplayManager>
    {
        [SerializeField]
        private List<GameObject> infoPanels = null;

        private readonly List<IInfoDisplay> infoDisplays = new();
        private IInfoDisplay displayingPanel;
        private GameObject shade;
        public bool IsDisplaying => displayingPanel != null;

        protected override void Awake()
        {
            base.Awake();
            if (!IsPrimary) return;

            SceneManager.activeSceneChanged += ResetDisplay;

            // 상세 보기를 읽는 동안 뒤쪽의 카드나 자세 선택으로 클릭이 넘어가지 않게 한다.
            GetComponent<Canvas>().sortingOrder = 20;
            if (!TryGetComponent<GraphicRaycaster>(out _)) gameObject.AddComponent<GraphicRaycaster>();
            shade = new GameObject("Detail Shade", typeof(RectTransform));
            var rect = (RectTransform)shade.transform;
            rect.SetParent(transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            shade.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            shade.SetActive(false);
        }

        protected override void OnDestroy()
        {
            SceneManager.activeSceneChanged -= ResetDisplay;
            base.OnDestroy();
        }

        private void ResetDisplay(Scene previous, Scene next)
        {
            CloseDisplay();
        }

        private void Start()
        {
            foreach (var infoPanel in infoPanels)
            {
                var infoDisplay = infoPanel.GetComponent<IInfoDisplay>();
                infoDisplays.Add(infoDisplay);
                infoDisplay.SetActiveDisplay(false);
            }
        }

        public bool CloseDisplay()
        {
            if (!IsDisplaying) return false;
            displayingPanel.SetActiveDisplay(false);
            displayingPanel = null;
            shade.SetActive(false);
            return true;
        }

        public bool TryDisplay(GameObject target)
        {
            if (IsDisplaying || target == null || FindObjectOfType<GameManager>()?.IsConfirming == true ||
                FindObjectOfType<Strategium.DeckManager>()?.IsUsingEscape == true) return false;
            foreach (var display in infoDisplays)
            {
                if (!display.TrySetDisplayData(target)) continue;

                EventSystem.current?.SetSelectedGameObject(null);
                displayingPanel = display;
                shade.SetActive(true);
                display.SetActiveDisplay(true);
                display.DisplayInfo();
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!IsPrimary || !Input.GetMouseButtonDown(1) || Input.GetMouseButton(0)) return;
            if (CloseDisplay()) return;

            EventSystem events = EventSystem.current;
            if (events == null) return;
            PointerEventData pointer = new(events) { position = Input.mousePosition };
            List<RaycastResult> hits = new();
            events.RaycastAll(pointer, hits);
            if (hits.Count > 0)
            {
                TryDisplay(hits[0].gameObject);
                return;
            }

            Camera camera = Camera.main;
            if (camera == null) return;
            foreach (var hit in Physics.RaycastAll(camera.ScreenPointToRay(Input.mousePosition)))
                if (TryDisplay(hit.collider.gameObject)) return;
        }
    }

    public interface IInfoDisplay
    {
        bool TrySetDisplayData(GameObject target);
        void DisplayInfo();
        void SetActiveDisplay(bool value);
    }
}
