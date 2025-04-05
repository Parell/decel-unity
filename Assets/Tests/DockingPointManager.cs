using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class DockingPointManager : MonoBehaviour
    {
        public static DockingPointManager Instance;
        public List<DockPoint> dockPoints;

        private void Start()
        {
            Instance = this;
        }
    }
}
