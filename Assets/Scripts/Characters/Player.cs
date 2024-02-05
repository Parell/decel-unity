using UnityEngine;

namespace Decel
{
    public class Player : MonoBehaviour
    {
        private Character2D character2D;

        private void Start()
        {
            character2D = GetComponent<Character2D>();
        }

        private void Update()
        {
            var move = 0;

            if (Input.GetKey(KeyCode.A))
            {
                move = -1;
            }
            else if (Input.GetKey(KeyCode.D))
            {
                move = 1;
            }

            var jump = Input.GetKey(KeyCode.Space);

            character2D.Move(move, false, jump);
        }
    }
}
