using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace Room.UI
{
    public class Timer : MonoBehaviour
    {
        [SerializeField]
        private TextMeshProUGUI timeText;
        public UnityEvent OnTimeout { private set; get; } = new();

        private float endTime;
        private bool startsTimer = false;

        private void Update()
        {
            if (!startsTimer) return;

            float remaining = endTime - Time.realtimeSinceStartup;
            timeText.text = Mathf.CeilToInt(Mathf.Max(0f, remaining)).ToString();
            if (remaining <= 0f)
            {
                startsTimer = false;
                OnTimeout.Invoke();
            }
        }

        public void StartTimer(float duration)
        {
            endTime = Time.realtimeSinceStartup + duration;
            startsTimer = true;
            timeText.text = Mathf.CeilToInt(duration).ToString();
        }

        public void StopTimer()
        {
            if (!startsTimer) return;
            startsTimer = false;
            timeText.text = string.Empty;
        }

        public void ShowMessage(string message)
        {
            StopTimer();
            RectTransform panel = (RectTransform)transform;
            panel.SetAsLastSibling();
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(520f, 90f);
            timeText.text = $"Match stopped. {message}\nLeave the room to play again.";
        }
    }
}
