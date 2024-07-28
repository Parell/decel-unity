using UnityEngine;

namespace Decel
{
    public class ExplosionEffect : MonoBehaviour
    {
        [SerializeField] private Vector2 scaleRange;
        [SerializeField] private float speed;
        private float maxScale;
        private float scale;

        private void Start()
        {
            maxScale = Random.Range(scaleRange.x, scaleRange.y);
        }

        private void OnEnable()
        {
            scale = maxScale;
            transform.localScale = Vector3.one * scale;
        }

        private void Update()
        {
            scale = Mathf.MoveTowards(scale, 0, speed * Time.deltaTime);

            transform.localScale = Vector3.one * scale;

            if (scale == 0)
            {
                var body = GetComponent<Body>();
                PhysicsManager.Instance.RemoveBody(body);
                PoolManager.Deallocate(gameObject);
            }
        }
    }
}
