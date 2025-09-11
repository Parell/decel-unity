using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Fragment : MonoBehaviour, IDamageable
    {
        //public float weight;
        public List<Fragment> connectedNodes;
        private Body body;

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
        }

        private void BreakConnections()
        {
            for (int i = 0; i < connectedNodes.Count; i++)
            {
                connectedNodes[i].connectedNodes.Remove(this);
            }
            transform.SetParent(GameObject.Find("Local").transform);
            //body.rb.isKinematic = false;
            //body.enabled = true;

            //var size = fragmentMesh.bounds.size;
            //float density = parentSize.x * parentSize.y * parentSize.z / parentMass;
            //fragment.GetComponent<Body>().bodyData.mass = size.x * size.y * size.z / density;

            //activate rigidbody, body and add to simulation, add a timer for fading away / drop scale to zero
        }
    }
}
