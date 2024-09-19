using UnityEngine;

namespace Decel
{
    public class TestQuestStep : QuestStep
    {
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha0))
            {
                Finish();
            }
        }
    }
}
