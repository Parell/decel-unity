using UnityEngine;

namespace Decel
{
    [ExecuteInEditMode]
    public class Test : MonoBehaviour
    {
        public float dot;
        public Vector3 vector1;
        public Vector3 vector2;

        private void Update()
        {
            dot = Vector3.Dot(vector1.normalized, vector2.normalized);
        }
    }
}
