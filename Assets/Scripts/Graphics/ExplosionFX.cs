using UnityEngine;

namespace Decel
{
    public class ExplosionFX : MonoBehaviour
    {
        [SerializeField] private float scale;
        [SerializeField] private float maxScale = 20;
        [SerializeField] private float speed = 20;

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
