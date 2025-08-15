using UnityEngine;

namespace Decel
{
    public class DockPoint : MonoBehaviour
    {
        public Transform point;
        public Body body;
        // [SerializeField] private float minimumDistance = 10;
        // [SerializeField] private float minimumVelocity = 5;
        // private Vessel dockingVessel;
        // private bool exiting;
        // private bool saved = true;

        private void FixedUpdate()
        {
            // if (Time.frameCount % 10 == 0 && dockingVessel != null)
            // {
            //     if (exiting)
            //     {
            //         exiting = false;
            //         saved = false;
            //         dockingVessel.docking = false;
            //         dockingVessel = null;
            //         return;
            //     }

            //     if (dockingVessel.hasInputs)
            //     {
            //         return;
            //     }

            //     //Grab vessel

            //     // dockingVessel.docking = true;

            //     // if (dockingVessel.type == Vessel.VesselType.Player && dockingVessel.docking)
            //     // {
            //     //     if (MenuManager.Instance.saveLoadScreen.activeSelf == false && !saved
            //     //     && (point.position - dockingVessel.body.rb.position).sqrMagnitude < (minimumDistance * minimumDistance)
            //     //     && (body.rb.velocity - dockingVessel.body.rb.velocity).sqrMagnitude < (minimumVelocity * minimumVelocity))
            //     //     {
            //     //         saved = true;
            //     //         SavesManager.Instance.SaveGame();
            //     //         MenuManager.Instance.SaveLoadScreen(true);
            //     //     }

            //SavesManager.Instance.SaveGame();
            //saveLoadScreen.SetActive(true);
            //ToGameFocused(false);
            //     // }
            // }
        }

        // private void OnTriggerEnter(Collider other)
        // {
        //     if (dockingVessel == null) { dockingVessel = other.GetComponentInParent<Vessel>(); }
        // }

        // private void OnTriggerExit(Collider other)
        // {
        //     exiting = true;
        // }
    }
}
