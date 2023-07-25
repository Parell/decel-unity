using Buttons;
using UnityEngine;

public class TestBodySwitch : MonoBehaviour
{
    public Body newBody;

    [Button]
    private void Test()
    {
        PhysicsManager.MainBody = newBody;
    }
}
