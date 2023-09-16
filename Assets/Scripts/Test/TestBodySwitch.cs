using UnityEngine;

namespace Decel
{
    public class TestBodySwitch : MonoBehaviour
    {
        public Body newBody;

        [ContextMenu("Test")]
        private void Test()
        {
            PhysicsManager.MainBody = newBody;
        }
    }
}
