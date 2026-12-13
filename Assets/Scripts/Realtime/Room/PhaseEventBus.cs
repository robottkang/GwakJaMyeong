using System.Collections.Generic;
using UnityEngine.Events;

namespace Room
{
    public static class PhaseEventBus
    {
        private static readonly Dictionary<Phase, UnityEvent> events = new();

        public static void Subscribe(Phase phase, UnityAction listener)
        {
            if (!events.TryGetValue(phase, out UnityEvent phaseEvent))
            {
                phaseEvent = new UnityEvent();
                events.Add(phase, phaseEvent);
            }

            phaseEvent.AddListener(listener);
        }

        public static void Publish(Phase phase)
        {
            if (events.TryGetValue(phase, out UnityEvent phaseEvent))
                phaseEvent.Invoke();
        }

        public static void Clear()
        {
            events.Clear();
        }
    }
}
