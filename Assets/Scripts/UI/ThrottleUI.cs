using UnityEngine;

namespace Decel.UI
{
    public class ThrottleUI : MonoBehaviour
    {
        [SerializeField] private RectTransform arrowRectTransform;
        private Body mainBody;
        private Mover mover;
        private float[] heights;

        private void Update()
        {
            if (Time.frameCount % 10 == 0)
            {
                if (mainBody != PhysicsManager.MainBody)
                {
                    mainBody = PhysicsManager.MainBody;
                    mover = mainBody.GetComponent<Mover>();
                }

                var childRectTransforms = gameObject.GetComponentsInChildren<RectTransform>().ToList();
                childRectTransforms.RemoveRange(3, childRectTransforms.Count - 3);
                heights = new float[childRectTransforms.Count];

                for (int i = 0; i < childRectTransforms.Count; i++)
                {
                    heights[i] = childRectTransforms[i].position.y;
                }

                arrowRectTransform.position = new Vector3(arrowRectTransform.position.x, heights[mover.mainEngine], arrowRectTransform.position.z);
            }
        }
    }
}
