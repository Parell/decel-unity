using System;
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
        [SerializeField] private BodyData[] plotBodyData;
        [SerializeField] public Body referenceFrameBody;
        //private Task currentTask;
        private CancellationTokenSource cancellationTokenSource;
        private LineRenderer[] lineRenderers;
#if UNITY_EDITOR
        private bool inEditor => Application.isEditor && !Application.isPlaying;
#endif

        private void Start()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            cancellationTokenSource?.Cancel();
        }

        private void FixedUpdate()
        {
            if (plotTime <= 0 || stepSize <= 0)
            {
                steps = 0;
                return;
            }
            steps = Mathf.RoundToInt(plotTime / stepSize);

            // if (currentTask == null)
            // {
            //     //Debug.Log("Start");
            //     if (!PhysicsManager.Instance) { return; }

            //     lineRenderers = new LineRenderer[PhysicsManager.bodies.Count];
            //     for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            //     {
            //         if (PhysicsManager.bodies[i].TryGetComponent(out LineRenderer lineRenderer))
            //         {
            //             lineRenderers[i] = lineRenderer;
            //         }
            //     }



            //     cancellationTokenSource = new CancellationTokenSource();
            //     currentTask = Task.Run(() => UpdatePlot(), cancellationTokenSource.Token);

            //await currentTask;
            //}
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (inEditor)
            {
                if (plotTime <= 0 || stepSize <= 0)
                {
                    steps = 0;
                    return;
                }
                steps = Mathf.RoundToInt(plotTime / stepSize);
            }
        }
#endif

        private void UpdatePlot()
        {
            int length = PhysicsManager.bodyData.Count;
            plotBodyData = new BodyData[length];
            Vector3[][] plotPoints = new Vector3[length][];

            //Initalize
            for (int i = 0; i < length; i++)
            {
                //if (PhysicsManager.bodyData[i].type != BodyType.Vessel) { continue; }

                // save a body as the main body to use in each step of the offset? probaly dont have to and just offset on the trail renderers position

                BodyData data = PhysicsManager.bodyData[i];
                plotBodyData[i] = new BodyData(data.index, data.mass, data.position, data.velocity, Vector3.zero, false);
                plotPoints[i] = new Vector3[steps];
            }

            //Calculate
            for (int step = 0; step < steps; step++)
            {
                for (int i = 0; i < length; i++)
                {
                    plotBodyData[i].acceleration = PhysicsManager.Instance.Acceleration(i, plotBodyData[i].position);

                    // affected by accuracy 
                    plotBodyData[i].velocity += plotBodyData[i].acceleration * stepSize;
                    plotBodyData[i].position += plotBodyData[i].velocity * stepSize;

                    Vector3d nextPosition = plotBodyData[i].position;

                    plotPoints[i][step] = (Vector3)(nextPosition);
                }
            }

            //Plot
            for (int i = 0; i < length; i++)
            {
                if (lineRenderers[i] != null)
                {
                    Vector3[] newPlotPoints = plotPoints[i];

                    lineRenderers[i].positionCount = newPlotPoints.Length;
                    lineRenderers[i].SetPositions(newPlotPoints);
                }
            }

            //currentTask = null;
        }
    }
}