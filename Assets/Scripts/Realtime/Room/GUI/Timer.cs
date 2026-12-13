using TMPro;
using UnityEngine;

namespace Room.UI
{
    public class Timer : MonoBehaviour
    {
        [SerializeField]
        private TextMeshProUGUI timeText;

        private float endTime;
        private bool startsTimer = false;

        private void Update()
        {
            if (!startsTimer) return;

            float remaining = endTime - Time.realtimeSinceStartup;
            timeText.text = Mathf.CeilToInt(Mathf.Max(0f, remaining)).ToString();
            if (remaining <= 0f) startsTimer = false;
        }

        public void StartTimer(float duration)
        {
            gameObject.SetActive(true);
            endTime = Time.realtimeSinceStartup + duration;
            startsTimer = true;
            timeText.text = Mathf.CeilToInt(duration).ToString();
        }

        public void StopTimer()
        {
            startsTimer = false;
            timeText.text = string.Empty;
            gameObject.SetActive(false);
        }

        public void ShowMessage(string message)
        {
            StopTimer();
            gameObject.SetActive(true);
            RectTransform panel = (RectTransform)transform;
            panel.SetAsLastSibling();
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(520f, 90f);
            timeText.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
            timeText.text = $"대전이 중단되었습니다. {message}\n나가기를 눌러 돌아가세요.";
        }
    }
}
