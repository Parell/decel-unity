using System.Collections.Generic;
using UnityEngine;

public class TrajectoryController : MonoBehaviour
{
    [SerializeField] private float plotTime = 100;
    [SerializeField] private float stepSize = 0.01f;
    [SerializeField] private int steps;
    [SerializeField] private Body referenceFrame;
    public OriginController originController;
    [SerializeField] private float plotInterval = 1;
    private float plotUpdateTimer;
    private BodyData[] virtualBodyData;
    public List<Body> bodies;

    private void Update()
    {
        steps = Mathf.RoundToInt(plotTime / stepSize);

        if (!Application.isPlaying)
        {
            SimulationController.Instance.FindBodies();
            SimulationController.Instance.UpdateIndexes();
            virtualBodyData = new BodyData[bodies.Count];
            UpdatePlot();

            return;
        }

        plotUpdateTimer -= Time.deltaTime;
        if (plotUpdateTimer < 0)
        {
            UpdatePlot();
            plotUpdateTimer = plotInterval;
        }
    }

    private void UpdatePlot()
    {
        var plotPoints = new Vector3[virtualBodyData.Length][];

        var referenceFrameIndex = 0;
        var referenceBodyInitialPosition = Vector3d.zero;

        for (int i = 0; i < virtualBodyData.Length; i++)
        {
            virtualBodyData[i] = new BodyData(i, bodies[i].bodyData.mass, bodies[i].bodyData.position, bodies[i].bodyData.velocity);
            plotPoints[i] = new Vector3[steps];

            if (referenceFrame != null && bodies[i] == referenceFrame)
            {
                referenceFrameIndex = i;
                referenceBodyInitialPosition = virtualBodyData[i].position;
            }

            //var mover = bodies[i].GetComponent<Mover>();
            //if (mover)
            //{
            //    maneuvers = new List<Maneuver>();

            //    mover.maneuvers.ForEach((item) =>
            //    {
            //        maneuvers.Add(new Maneuver(item));
            //    });
            //}
        }

        for (int step = 0; step < steps; step++)
        {
            var referenceBodyPosition = (referenceFrame != null) ? virtualBodyData[referenceFrameIndex].position : Vector3d.zero;

            for (int i = 0; i < virtualBodyData.Length; i++)
            {
                // Only needs to happen once

                //var mover = bodies[i].GetComponent<Mover>();

                //if (mover)
                //{
                //    for (int j = 0; j < maneuvers.Count; j++)
                //    {
                //        if ((step * stepSize) > maneuvers[j].startTime)
                //        {
                //            if (maneuvers[j].duration > 0)
                //            {
                //                virtualBodyData[i].AddConstantAcceleration(maneuvers[j].direction, maneuvers[j].acceleration, stepSize);

                //                maneuvers[j].duration -= stepSize;
                //            }
                //        }
                //    }
                //}

                var data = Integrate(i, virtualBodyData, stepSize);

                virtualBodyData[i].position += data.Item1;
                virtualBodyData[i].velocity += data.Item2;

                var nextPosition = virtualBodyData[i].position;

                if (referenceFrame != null)
                {
                    var referenceFrameOffset = referenceBodyPosition - referenceBodyInitialPosition;
                    nextPosition -= referenceFrameOffset;
                }
                if (referenceFrame != null && i == referenceFrameIndex)
                {
                    nextPosition = referenceBodyInitialPosition;
                }

                if (bodies[i].scaledObject)
                {
                    plotPoints[i][step] = (Vector3)(nextPosition / Constants.SCALE - originController.scaledOriginPosition);
                }
                else
                {
                    plotPoints[i][step] = (Vector3)(nextPosition - originController.localOriginPosition);
                }
            }
        }

        for (int bodyIndex = 0; bodyIndex < virtualBodyData.Length; bodyIndex++)
        {
            LineRenderer lineRenderer;

            // only add a point every fue steps and the last point
            if (bodies[bodyIndex].scaledObject)
            {
                lineRenderer = bodies[bodyIndex].scaledObject.GetComponent<LineRenderer>();
            }
            else
            {
                lineRenderer = bodies[bodyIndex].GetComponent<LineRenderer>();
            }


            if (lineRenderer)
            {
                //Reduces 1000 points to 700 points, probely better to use gpu line
                //Vector3[] newPlotPoints = Algorithms.RamerDouglasPeucker(plotPoints[bodyIndex].ToList(), 0.2f).ToArray();

                var newPlotPoints = plotPoints[bodyIndex];

                lineRenderer.positionCount = newPlotPoints.Length;
                lineRenderer.SetPositions(newPlotPoints);
            }
        }
    }

    private (Vector3d, Vector3d) Integrate(int index, BodyData[] bodyData, float stepSize)
    {
        Vector3d Gravity(Vector3d position)
        {
            var acceleration = Vector3d.zero;

            for (int i = 0; i < bodyData.Length; i++)
            {
                if (i == index) { continue; }

                var r = bodyData[i].position - position;

                acceleration += r * (Constants.G * bodyData[i].mass) / Mathd.Pow(r.magnitude, 3);
            }

            return acceleration;
        }

        Vector3d Velocity(Vector3d position, float stepSize)
        {
            return bodyData[index].velocity + Gravity(position) * stepSize;
        }

        Vector3d Acceleration(Vector3d velocity, float stepSize)
        {
            return Gravity(bodyData[index].position) + Gravity(bodyData[index].position + velocity * stepSize) * stepSize;
        }

        Vector3d k1, k2, k3, k4, position, velocity;
        {
            k1 = Acceleration(bodyData[index].velocity, 0);
            k2 = Acceleration(bodyData[index].velocity + stepSize * 0.5f * k1, stepSize * 0.5f);
            k3 = Acceleration(bodyData[index].velocity + stepSize * 0.5f * k2, stepSize * 0.5f);
            k4 = Acceleration(bodyData[index].velocity + stepSize * -k3, stepSize);

            velocity = stepSize / 6 * (k1 + 2 * k2 + 2 * k3 + k4);
        }
        {
            k1 = Velocity(bodyData[index].position, 0);
            k2 = Velocity(bodyData[index].position + stepSize * 0.5f * k1, stepSize * 0.5f);
            k3 = Velocity(bodyData[index].position + stepSize * 0.5f * k2, stepSize * 0.5f);
            k4 = Velocity(bodyData[index].position + stepSize * -k3, stepSize);

            position = stepSize / 6 * (k1 + 2 * k2 + 2 * k3 + k4);

            return (position, velocity);
        }
    }
}
