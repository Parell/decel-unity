using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Decel
{
    [ExecuteAlways]
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager Instance;
        [SerializeField] private float plotTime;
        [SerializeField] private float stepSize;
        [SerializeField] private int steps;
        public bool updatePlot;
        [SerializeField] private BodyData[] copiedBodyData;
        public Body referenceFrameBody;
        private Task currentTask;
        //private CancellationTokenSource cancellationTokenSource;

        //private LineRenderer[] lineRenderers;
        //private Vector3[][] plotData;
        // #if UNITY_EDITOR
        //         private bool inEditor => Application.isEditor && !Application.isPlaying;
        // #endif

        private void Start()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            //cancellationTokenSource?.Cancel();
        }

        //#if UNITY_EDITOR
        private void Update()
        {
            //&& updatePlot == true
            //if (inEditor == false && currentTask == null)
            //{
            // if (plotTime <= 0 || stepSize == 0)
            // {
            //     steps = 0;
            // }
            // else
            // {
            //     steps = Mathf.RoundToInt(Mathf.Abs(plotTime / stepSize));
            // }

            // var bodyData = PhysicsManager.bodyData;
            // copiedBodyData = new BodyData[bodyData.Count];
            // var plotData = new Vector3[bodyData.Count][];

            // for (int i = 0; i < bodyData.Count; i++)
            // {
            //     if (bodyData[i].type == BodyType.Vessel || bodyData[i].type == BodyType.Celestial)
            //     {
            //         copiedBodyData[i] = new BodyData(bodyData[i].index, bodyData[i].type, bodyData[i].mass, bodyData[i].position, bodyData[i].velocity, bodyData[i].angularVelocity, bodyData[i].forceKinematic);
            //         plotData[i] = new Vector3[steps];
            //     }
            // }

            // for (int i = 0; i < copiedBodyData.Length; i++)
            // {
            //     int index = copiedBodyData[i].index;

            //     for (int step = 0; step < steps; step++)
            //     {
            //         copiedBodyData[index].acceleration = PhysicsManager.Instance.Acceleration(index, copiedBodyData[index].position);

            //         copiedBodyData[index].velocity += copiedBodyData[index].acceleration * stepSize;
            //         copiedBodyData[index].position += (copiedBodyData[index].velocity - referenceFrameBody.bodyData.velocity) * stepSize;

            //         plotData[index][step] = (Vector3)copiedBodyData[index].position;
            //     }
            // }

            // cancellationTokenSource = new CancellationTokenSource();
            // currentTask = Task.Run(() => SimulatePlot(), cancellationTokenSource.Token);
            // await currentTask;

            // for (int i = 0; i < copiedBodyData.Length; i++)
            // {
            //     int index = copiedBodyData[i].index;

            //     var lineRenderer = PhysicsManager.bodies[index].lineRenderer;

            //     if (lineRenderer == null) { continue; }

            //     lineRenderer.positionCount = steps;
            //     lineRenderer.SetPositions(plotData[index]);
            // }

            // currentTask = null;
            // updatePlot = false;
            //}
        }
        //#endif
    }
}

// lineRenderers = new LineRenderer[plotBodyData.Count];

// for (int i = 0; i < plotBodyData.Count; i++)
// {
//     if (PhysicsManager.bodies[plotBodyData[i].index].TryGetComponent(out LineRenderer lineRenderer))
//     {
//         lineRenderers[i] = lineRenderer;
//     }

//     if (lineRenderers[i] == null) { continue; }

//     Vector3[] plotPositions = plotData[i];

//     lineRenderers[i].positionCount = plotData.Length;
//     lineRenderers[i].SetPositions(plotPositions);
// }

// updatePlot = false;