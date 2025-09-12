using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Fragment : MonoBehaviour, IDamageable
    {
        [SerializeField] private int health;
        public float density = 10;
        public Vector3 accelerations;
        [HideInInspector] public List<Fragment> connectedNodes;
        [HideInInspector] public Body parentsBody;

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        private void OnCollisionEnter(Collision collision)
        {
            float velocity = MathExtentions.FastMagnitude(collision.relativeVelocity);
            if (velocity > 10)
            {
                Damage(1 + (int)(velocity / 20));
            }
        }

        public void ResetHealth()
        {
            Health = MaxHealth;
        }

        public void Damage(int amount)
        {
            if (Health == 0) { return; }

            Health = Mathf.Clamp(Health - amount, 0, MaxHealth);

            if (Health <= 0)
            {
                Health = 0;
                BreakConnections();
            }

            health = Health;
        }

        private void BreakConnections()
        {
            for (int i = 0; i < connectedNodes.Count; i++)
            {
                connectedNodes[i].connectedNodes.Remove(this);
            }
            transform.SetParent(GameObject.Find("Local").transform);

            var rigidbody = gameObject.AddComponent<Rigidbody>();
            var fragmentBody = gameObject.AddComponent<Body>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            rigidbody.angularDrag = 0;

            fragmentBody.rb = rigidbody;
            fragmentBody.bodyData.position = (Vector3d)transform.position;
            fragmentBody.bodyData.velocity = parentsBody.bodyData.velocity;

            var fragmentMesh = gameObject.GetComponent<MeshRenderer>();
            var size = fragmentMesh.bounds.size;
            fragmentBody.bodyData.mass = size.x * size.y * size.z / density;
            fragmentBody.bodyData.mass = 100;
            fragmentBody.Collisions(true);
            PhysicsManager.Instance.AddBody(fragmentBody);
        }
    }
}
