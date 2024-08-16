using UnityEngine;

namespace Decel
{
    public class DistantObject : MonoBehaviour
    {
        [SerializeField] private bool flareEnabled;
        [SerializeField] private Thruster mainThruster;
        [SerializeField] private bool generateBillboard;
        [SerializeField] private bool trajectory;
    }
}
