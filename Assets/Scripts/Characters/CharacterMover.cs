using UnityEngine;

namespace Decel
{
    public class CharacterMover : MonoBehaviour
    {
        public bool isGrounded;
        public float acceleration;
        public int staggerLevel;
        public bool eva;

        private void Start()
        {

        }

        private void Update()
        {
            //interact inputs

            if (eva)
            {
                // eva inputs
            }
            else
            {
                // normal walking inputs
            }
        }

        private void FixedUpdate()
        {
            //forces
        }

        private void CheckGrounded()
        {
            isGrounded = true;
            var gees = acceleration / Constant.G0;

            if (gees < 2)
            {
                staggerLevel = 0;
            }
            else if (gees >= 2)
            {
                staggerLevel = 1;
            }
            else
            {
                staggerLevel = 2;
            }
        }

        //walk
        //aim
        //interact
        //animation
        //sound

        //fix camera up to floor or planets surface
    }
}
