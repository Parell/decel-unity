using UnityEngine;

namespace Decel
{
    public class TestQuestStep : MissionStep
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
