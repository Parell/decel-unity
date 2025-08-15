using UnityEngine;

namespace Decel
{
    public class TestMissionStep : MissionStep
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
