using UnityEngine;

namespace Decel
{
    public enum BodyType
    {
        Celestial, Vessel, Missile, Bullet, Other
    }

    [System.Serializable]
    public class BodyData
    {
        [HideInInspector] public int index;
        public BodyType type;
        public double mass = 1;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3d acceleration;
        public Vector3 angularVelocity;
        public Vector3 localPosition;
        public Body localBody;
        public bool forceKinematic;

        public BodyData() { }

        public BodyData(int index, BodyType type, double mass, Vector3d position, Vector3d velocity, Vector3 angularVelocity, bool forceKinematic)
        {
            this.index = index;
            this.type = type;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.angularVelocity = angularVelocity;
            this.forceKinematic = forceKinematic;
        }
    }

    [System.Serializable]
    public class Keplerian
    {
        public Body parentBody;
        public double a;
        public double e;
        public double w;
        public double lAN;
        public double i;
        public double meanAnomaly;
        public double eAnomaly;
        public double trueAnomaly;
        public double t;
        public double sphereOfInfluence;

        public static Keplerian CartesianToKeplerian(BodyData body, BodyData otherBody)
        {
            Keplerian keplerian = new Keplerian();

            double mu = otherBody.mass * Constant.G;
            Vector3d relVelocity = otherBody.velocity - body.velocity;
            Vector3d relPosition = otherBody.position - body.position;
            Vector3d momentumVector = Vector3d.Cross(relVelocity, relPosition);
            Vector3d eVector = (Vector3d.Cross(momentumVector, relVelocity) / mu) - (relPosition / relPosition.magnitude);
            Vector3d n = new Vector3d(-momentumVector.x, momentumVector.y, 0);

            keplerian.e = eVector.magnitude;

            if (Vector3d.Dot(relPosition, relVelocity) >= 0)
            {
                keplerian.trueAnomaly = Mathd.Acos(Vector3d.Dot(eVector, relPosition) / (eVector.magnitude * relPosition.magnitude));
            }
            else
            {
                keplerian.trueAnomaly = (2 * Mathd.PI) - Mathd.Acos(Vector3d.Dot(eVector, relPosition) / (eVector.magnitude * relPosition.magnitude));
            }

            keplerian.i = Mathd.Acos(momentumVector.y / momentumVector.magnitude) * (180 / Mathd.PI);

            keplerian.eAnomaly = 2 * Mathd.Acos(Mathd.Tan(keplerian.trueAnomaly / 2) / Mathd.Sqrt((1 + eVector.magnitude) / (1 - eVector.magnitude)));

            if (n.x >= 0)
            {
                keplerian.lAN = Mathd.Acos(n.y / n.magnitude);
            }
            else
            {
                keplerian.lAN = (2 * Mathd.PI) - Mathd.Acos(n.y / n.magnitude);
            }

            if (eVector.z >= 0)
            {
                keplerian.w = Mathd.Acos(Vector3d.Dot(n, eVector) / n.magnitude * eVector.magnitude);
            }
            else
            {
                keplerian.w = (2 * Mathd.PI) - Mathd.Acos(Vector3d.Dot(n, eVector) / n.magnitude * eVector.magnitude);
            }

            keplerian.meanAnomaly = keplerian.eAnomaly - (eVector.magnitude * Mathd.Sin(keplerian.eAnomaly));

            keplerian.a = 1 / ((2 / relPosition.magnitude) - (Mathd.Pow(relVelocity.magnitude, 2) / mu));

            keplerian.eAnomaly *= Mathd.Rad2Deg;
            keplerian.meanAnomaly *= Mathd.Rad2Deg;
            keplerian.trueAnomaly *= Mathd.Rad2Deg;
            keplerian.lAN *= Mathd.Rad2Deg;
            keplerian.w *= Mathd.Rad2Deg;

            keplerian.sphereOfInfluence = 0.9431f * keplerian.a * Mathd.Pow(body.mass / otherBody.mass, 0.4f);

            keplerian.t = Mathd.Sqrt(4 * (Mathd.PI * Mathd.PI) / mu * Mathd.Pow(keplerian.a, 3));

            return keplerian;
        }

        public (Vector3d position, Vector3d velocity) KeplerianToCartesian(Keplerian keplerian)
        {
            // https://downloads.rene-schwarz.com/download/M001-Keplerian_Orbit_Elements_to_Cartesian_State_Vectors.pdf
            // take mean anomaly
            // use Newton-Raphson till we approach mean anomaly at time t
            // use eccentric anomaly and t to calculate true anomaly at time t
            // use to find position and velocity

            return (Vector3d.zero, Vector3d.zero);
        }
    }
}