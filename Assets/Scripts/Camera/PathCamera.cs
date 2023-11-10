using UnityEngine;

namespace Decel
{
    public class PathCamera : MonoBehaviour
    {
        [SerializeField] private float pathSpeed = 3;
        [SerializeField] private Transform pathParent;
        private Transform targetPoint;
        private int pathIndex;

        private void Start()
        {
            if (pathParent != null)
            {
                targetPoint = pathParent.GetChild(pathIndex);
                pathIndex = 0;
            }
        }

        private void Update()
        {
            if (pathParent != null)
            {
                transform.position = Vector3.MoveTowards(transform.position, targetPoint.position, pathSpeed * Time.deltaTime);
                if ((targetPoint.position - transform.position).sqrMagnitude < 0.1f * 0.1f)
                {
                    pathIndex++;
                    pathIndex %= pathParent.childCount;
                    targetPoint = pathParent.GetChild(pathIndex);
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (pathParent != null)
            {
                Vector3 fromPosition;
                Vector3 toPosition;
                for (int i = 0; i < pathParent.childCount; i++)
                {
                    fromPosition = pathParent.GetChild(i).position;
                    toPosition = pathParent.GetChild((i + 1) % pathParent.childCount).position;
                    Gizmos.color = Color.red;
                    Gizmos.DrawLine(fromPosition, toPosition);
                }
            }
        }
    }
}