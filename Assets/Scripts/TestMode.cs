using UnityEngine;

namespace Decel
{
    public class TestMode : MonoBehaviour
    {
        public Body body;

        private void Start()
        {
            body = GetComponent<Body>();
            body.Collision(true);
        }
    }
}
