using System;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-100)]
    public class EventsManager : MonoBehaviour
    {
        public static EventsManager Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        public event Action<Quest> onStartQuest;
        public void StartQuest(Quest quest)
        {
            if (onStartQuest != null)
            {
                onStartQuest(quest);
            }
        }

        public event Action<Quest> onAdvanceQuest;
        public void AdvanceQuest(Quest quest)
        {
            if (onAdvanceQuest != null)
            {
                onAdvanceQuest(quest);
            }
        }

        public event Action<Quest> onQuestStateChange;
        public void QuestStateChange(Quest quest)
        {
            if (onQuestStateChange != null)
            {
                onQuestStateChange(quest);
            }
        }
    }
}
