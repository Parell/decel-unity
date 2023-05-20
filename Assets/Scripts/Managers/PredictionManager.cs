using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[ExecuteAlways]
public class PredictionManager : MonoBehaviour
{
    [SerializeField] private float plotTime = 100;
    [SerializeField] private float stepSize = 0.01f;
    [SerializeField] private int steps;
    public Body referenceFrame;
    //public ReferanceFrameController endlessController;
    [SerializeField] private float plotInterval = 1;
    private float plotUpdateTimer;
    [SerializeField] private List<Body> bodies;
    [SerializeField] private BodyData[] bodyData;
    [SerializeField] private BodyData[] virtualBodyData;

    public void FindBodies()
    {
        bodies = FindObjectsOfType<Body>().ToList();
        UpdateIndexes();
    }

    public void UpdateIndexes()
    {
        bodyData = new BodyData[bodies.Count];

        for (int i = 0; i < bodies.Count; i++)
        {
            bodies[i].bodyData.index = i;

            bodyData[i] = bodies[i].bodyData;
        }
    }

    private void Update()
    {
        steps = Mathf.RoundToInt(plotTime / stepSize);

        if (!Application.isPlaying)
        {
            FindBodies();
            UpdateIndexes();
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
        //Initalize
        Vector3[][] plotPoints = new Vector3[virtualBodyData.Length][];

        var referenceFrameIndex = 0;
        var referenceBodyInitialPosition = Vector3d.zero;

        for (int i = 0; i < virtualBodyData.Length; i++)
        {
            virtualBodyData[i] = new BodyData(i, bodies[i].bodyData.mass, 
                bodies[i].bodyData.position, bodies[i].bodyData.velocity, 
                bodies[i].bodyData.masconDistance, bodies[i].bodyData.masconData);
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

        //Update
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

                var data = PhysicsManager.Integrate(i, virtualBodyData, stepSize);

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

                plotPoints[i][step] = (Vector3)nextPosition;
            }
        }

        //Plot data
        for (int bodyIndex = 0; bodyIndex < virtualBodyData.Length; bodyIndex++)
        {
            LineRenderer lineRenderer;

            // only add a point every fue steps and the last point

            lineRenderer = bodies[bodyIndex].GetComponent<LineRenderer>();

            if (lineRenderer)
            {
                //Reduces 1000 points to 700 points, probely better to use gpu line
                //Vector3[] newPlotPoints = Algorithms.RamerDouglasPeucker(plotPoints[bodyIndex].ToList(), 0.2f).ToArray();

                Vector3[] newPlotPoints = plotPoints[bodyIndex];

                lineRenderer.positionCount = newPlotPoints.Length;
                lineRenderer.SetPositions(newPlotPoints);
            }
        }
    }
}
