using System;
using UnityEngine;

namespace Decel
{
    [Serializable]
    public class BodyData
    {
        [HideInInspector] public int index;
        public double mass;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3d acceleration;
        public bool noGravity;
        public Mascon[] mascons;
        public Keplerian Keplerian;

        public BodyData() { }

        public BodyData(int index, double mass, Vector3d position, Vector3d velocity, bool noGravity, Mascon[] mascons)
        {
            this.index = index;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.noGravity = noGravity;
            this.mascons = mascons;
        }
    }

    [Serializable]
    public class Mascon
    {
        public Vector3 position;
        public double density;
        public double radius;
        public double volume;

        public Mascon(Vector3 position, double density, double radius, double volume)
        {
            this.position = position;
            this.density = density;
            this.radius = radius;
            this.volume = volume;
        }
    }

    [Serializable]
    public class Keplerian
    {
        public double a;
        public double e;
        public double w;
        public double lAN;
        public double i;
        public double meanAnomaly;
        public double eAnomaly;
        public double trueAnomaly;
        public double t;

        public void CartesianToKeplerian(Body referenceBody, Vector3d position, Vector3d velocity)
        {
            if (referenceBody == null) { return; }

            double mu = referenceBody.bodyData.mass * Constant.G;
            Vector3d relVelocity = referenceBody.bodyData.velocity - velocity;
            Vector3d relPosition = referenceBody.bodyData.position - position;
            Vector3d momentumVector = Vector3d.Cross(relVelocity, relPosition);
            Vector3d eVector = (Vector3d.Cross(momentumVector, relVelocity) / mu) - (relPosition / relPosition.magnitude);
            Vector3d n = new Vector3d(-momentumVector.x, momentumVector.y, 0);

            e = eVector.magnitude;

            if (Vector3d.Dot(relPosition, relVelocity) >= 0)
            {
                trueAnomaly = Mathd.Acos(Vector3d.Dot(eVector, relPosition) / (eVector.magnitude * relPosition.magnitude));
            }
            else
            {
                trueAnomaly = (2 * Mathd.PI) - Mathd.Acos(Vector3d.Dot(eVector, relPosition) / (eVector.magnitude * relPosition.magnitude));
            }

            i = Mathd.Acos(momentumVector.y / momentumVector.magnitude) * (180 / Mathd.PI);

            eAnomaly = 2 * Mathd.Acos(Mathd.Tan(trueAnomaly / 2) / Mathd.Sqrt((1 + eVector.magnitude) / (1 - eVector.magnitude)));

            if (n.x >= 0)
            {
                lAN = Mathd.Acos(n.y / n.magnitude);
            }
            else
            {
                lAN = (2 * Mathd.PI) - Mathd.Acos(n.y / n.magnitude);
            }

            if (eVector.z >= 0)
            {
                w = Mathd.Acos(Vector3d.Dot(n, eVector) / n.magnitude * eVector.magnitude);
            }
            else
            {
                w = (2 * Mathd.PI) - Mathd.Acos(Vector3d.Dot(n, eVector) / n.magnitude * eVector.magnitude);
            }

            meanAnomaly = eAnomaly - (eVector.magnitude * Mathd.Sin(eAnomaly));

            a = 1 / ((2 / relPosition.magnitude) - (Mathd.Pow(relVelocity.magnitude, 2) / mu));

            eAnomaly *= Mathd.Rad2Deg;
            meanAnomaly *= Mathd.Rad2Deg;
            trueAnomaly *= Mathd.Rad2Deg;
            lAN *= Mathd.Rad2Deg;
            w *= Mathd.Rad2Deg;

            t = Mathd.Sqrt(4 * (Mathd.PI * Mathd.PI) / mu * Mathd.Pow(a, 3));
        }

        public Tuple<Vector3d, Vector3d> KeplerianToCartesian()
        {
            return new Tuple<Vector3d, Vector3d>(Vector3d.zero, Vector3d.zero);
        }
    }
}
