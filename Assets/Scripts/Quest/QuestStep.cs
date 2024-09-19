using UnityEngine;

namespace Decel
{
    public abstract class QuestStep : MonoBehaviour
    {
        public bool isFinished;
        public Quest quest;
        public int stepIndex;

        public void Initialize(Quest quest, int stepIndex)
        {
            this.quest = quest;
            this.stepIndex = stepIndex;
        }

        public void Finish()
        {
            if (!isFinished)
            {
                isFinished = true;
                EventsManager.Instance.AdvanceQuest(quest);
                Destroy(gameObject);
            }
        }
    }
}
