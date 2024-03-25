using UnityEngine;
using Unity.Burst;
using Unity.Jobs;
using Unity.Collections;

namespace Decel
{
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager Instance;
        public Body referenceFrameBody;
        [SerializeField] private float plotLength;
        [SerializeField] private float stepSize;
        [SerializeField] private int steps;
        [SerializeField] private float timerInterval = 10;
        private float timer;

        //private BodyData[] virtualBodyData;
        // private bool interuptCalculations

        private void Start()
        {
            Instance = this;

            timer = timerInterval;
        }

        private void Update()
        {
            timer -= Time.deltaTime;

            if (timer < timerInterval)
            {
                if (plotLength <= 0 || stepSize <= 0)
                {
                    steps = 0;
                    return;
                }
                steps = Mathf.RoundToInt(plotLength / stepSize);

                //UpdatePrediction();

                timer = timerInterval;
            }
        }

        private void UpdatePrediction()
        {
            var bodyData = PhysicsManager.bodyData;

            // must flatten array
            var plotData = new NativeArray<NativeArray<Vector3>>(bodyData.Count, Allocator.Persistent); // nested arrays not bittable 

            var masses = new NativeArray<double>(bodyData.Count, Allocator.Persistent);
            var positions = new NativeArray<Vector3d>(bodyData.Count, Allocator.Persistent);
            var velocities = new NativeArray<Vector3d>(bodyData.Count, Allocator.Persistent);

            for (int i = 0; i < bodyData.Count; i++)
            {
                masses[i] = bodyData[i].mass;
                positions[i] = bodyData[i].position;
                velocities[i] = bodyData[i].velocity;

                plotData[i] = new NativeArray<Vector3>(steps, Allocator.Persistent);
            }

            var job = new IntegrateMotionJob
            {
                steps = steps,
                stepSize = stepSize,
                masses = masses,
                positions = positions,
                velocities = velocities,
                plotData = plotData
            };
            job.Schedule().Complete();

            //input and output .Dispose()

            // for (int i = 0; i < length; i++)
            // {
            //     LineRenderer lineRenderer;
            //     lineRenderer = PhysicsManager.Bodies[i].scaledTransform.GetComponent<LineRenderer>();

            //     if (lineRenderer)
            //     {
            //         Vector3[] newPlotPoints = plotPoints[i];

            //         lineRenderer.positionCount = newPlotPoints.Length;
            //         lineRenderer.SetPositions(newPlotPoints);
            //     }
            // }
        }

        private struct IntegrateMotionJob : IJob
        {
            [ReadOnly] public int steps;
            [ReadOnly] public float stepSize;
            [ReadOnly] public NativeArray<double> masses;
            [ReadOnly] public NativeArray<Vector3d> positions;
            [ReadOnly] public NativeArray<Vector3d> velocities;

            [WriteOnly] public NativeArray<NativeArray<Vector3>> plotData; // must flatten array

            public void Execute()
            {
                for (int step = 0; step < steps; step++)
                {
                    for (int j = 0; j < positions.Length; j++)
                    {
                        var acceleration = Vector3d.one;
                        positions[j] += acceleration;
                        velocities[j] += acceleration;

                        // plotData[j][step] = positions[j];
                    }
                }
            }
        }
    }
}