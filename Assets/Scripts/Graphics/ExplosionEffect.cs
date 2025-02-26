using UnityEngine;

namespace Decel
{
    public class ExplosionEffect : MonoBehaviour
    {
        [SerializeField] private Vector2 scaleRange;
        [SerializeField] private float speed;
        private float maxScale;
        private float scale;

        private void OnEnable()
        {
            maxScale = Random.Range(scaleRange.x, scaleRange.y);
            scale = maxScale;
            transform.localScale = Vector3.one * scale;
        }

        private void Update()
        {
            scale = Mathf.MoveTowards(scale, 0, speed * Time.deltaTime);

            transform.localScale = Vector3.one * scale;

            if (scale <= 0)
            {
                PhysicsManager.Instance.RemoveBody(GetComponent<Body>());
                PoolManager.Deallocate(gameObject);
            }
        }
    }
}
