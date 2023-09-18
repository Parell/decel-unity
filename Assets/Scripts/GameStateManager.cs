using System.Collections;
using UnityEngine;

namespace Decel
{
    public class GameStateManager : MonoBehaviour
    {
        // match types: 1v1 duel

        // test connection

        // get spawn locations

        // get player ids

        // put objects in and out of low physics range

        // end game

        // manage time scale, check if player is manuvering (mouse triger, turning or in map screen) if so then stop time else if someone time warps and your not manuvering and not near a vessel time speeds up slowly to 2 times then 4...
        // lossy time scale is used to catch up players that are slightly behind "time scale initiator."

        // time scale initiator is the games true time.

        public static GameStateManager instance;
        [SerializeField] private double minPhysicsRange = 1000;
        [SerializeField] private double distanceToNearestBody;
        [SerializeField] private float lastResponseTime;
        [SerializeField] private float responseMinTime = 10f;
        [SerializeField] private bool missileInScene;

        private void Start()
        {
            instance = this;
        }

        public void InputHappened()
        {
            lastResponseTime = 0f;

            if (missileInScene == false && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High)
            {
                StartCoroutine(ToLowPhysics(true));
            }
        }

        private void FixedUpdate()
        {
            Body closestBody = Body.ClosestBody(PhysicsManager.MainBody);
            distanceToNearestBody = Body.RaycastDistance(PhysicsManager.MainBody, closestBody);

            lastResponseTime += Time.deltaTime;

            missileInScene = FindObjectOfType<Missile>() != null ? true : false;

            if (missileInScene == true && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High)
            {
                StartCoroutine(ToLowPhysics(true));
            }

            if (lastResponseTime > responseMinTime && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.Low
                && distanceToNearestBody > minPhysicsRange && missileInScene == false)
            {
                StartCoroutine(ToLowPhysics(false));
            }

            if (distanceToNearestBody < minPhysicsRange && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High && missileInScene == false)
            {
                StartCoroutine(ToLowPhysics(true));
            }
        }

        public IEnumerator ToLowPhysics(bool state)
        {
            yield return new WaitForFixedUpdate();

            if (state == true)
            {
                PhysicsManager.TimeScale = 1;

                foreach (Body body in PhysicsManager.Bodies)
                {
                    body.PhysicsMode(Body.PhysicsModes.Low);
                }
            }
            else
            {
                foreach (Body body in PhysicsManager.Bodies)
                {
                    body.PhysicsMode(Body.PhysicsModes.High);
                }
            }
        }
    }
}
