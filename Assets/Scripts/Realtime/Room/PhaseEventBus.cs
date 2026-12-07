using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Room
{
    public class PhaseEventBus : MonoBehaviour
    {
        private static readonly IDictionary<Phase, UnityEvent> Events = new Dictionary<Phase, UnityEvent>();
        private static readonly IDictionary<Phase, UnityEvent> Events1P = new Dictionary<Phase, UnityEvent>();
        private static readonly IDictionary<Phase, UnityEvent> Events2P = new Dictionary<Phase, UnityEvent>();

        public static void Subscribe(Phase eventType, UnityAction listener)
        {
            UnityEvent thisEvent;

            if (Events.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.AddListener(listener);
            }
            else
            {
                thisEvent = new UnityEvent();
                thisEvent.AddListener(listener);
                Events.Add(eventType, thisEvent);
            }
        }

        public static void Subscribe(Phase eventType, UserType userType, UnityAction listener)
        {
            UnityEvent thisEvent;
            var userEvents = userType switch
            {
                UserType.Player1 => Events1P,
                UserType.Player2 => Events2P,
                _ => throw new System.Exception()
            };

            if (userEvents.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.AddListener(listener);
            }
            else
            {
                thisEvent = new UnityEvent();
                thisEvent.AddListener(listener);
                userEvents.Add(eventType, thisEvent);
            }
        }

        public static void Unsubscribe(Phase eventType, UnityAction listener)
        {
            UnityEvent thisEvent;

            if (Events.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.RemoveListener(listener);
            }
        }

        public static void Unsubscribe(Phase eventType, UserType userType, UnityAction listener)
        {
            UnityEvent thisEvent;
            var userEvents = userType switch
            {
                UserType.Player1 => Events1P,
                UserType.Player2 => Events2P,
                _ => throw new System.Exception()
            };

            if (userEvents.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.RemoveListener(listener);
            }
        }

        public static void UnsubscribeAll(Phase eventType)
        {
            UnityEvent thisEvent;

            if (Events.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.RemoveAllListeners();
            }
        }

        public static void UnsubscribeAll(Phase eventType, UserType userType)
        {
            UnityEvent thisEvent;
            var userEvents = userType switch
            {
                UserType.Player1 => Events1P,
                UserType.Player2 => Events2P,
                _ => throw new System.Exception()
            };

            if (userEvents.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.RemoveAllListeners();
            }
        }

        public static void Clear()
        {
            Events.Clear();
            Events1P.Clear();
            Events2P.Clear();
        }

        public static void Publish(Phase eventType)
        {
            UnityEvent thisEvent;

            if (Events.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.Invoke();
            }
            
        }
        public static void Publish(Phase eventType, UserType userType)
        {
            UnityEvent thisEvent;
            var userEvents = userType switch
            {
                UserType.Player1 => Events1P,
                UserType.Player2 => Events2P,
                _ => throw new System.Exception()
            };

            if (userEvents.TryGetValue(eventType, out thisEvent))
            {
                thisEvent.Invoke();
            }
        }
    }
}
