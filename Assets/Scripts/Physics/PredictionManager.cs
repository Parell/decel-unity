using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Decel
{
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager Instance;
        public Body referenceFrameBody;

        private void Start()
        {
            Instance = this;

            // Debug.Log("Start of the method");

            // await HandleAsyncOperation();

            // Debug.Log("After the async operation");
        }
        // bool interuptCalculations

        // async Task HandleAsyncOperation()
        // {
        //     try
        //     {
        //         // Asynchronous operation
        //         await SomeAsyncOperation();
        //     }
        //     catch (Exception e)
        //     {
        //         Debug.Log($"error : {e.Message}");
        //     }
        // }

        // async Task SomeAsyncOperation()
        // {
        //     await Task.Delay(1000); // Simulating a time-consuming operation
        // }
    }
}