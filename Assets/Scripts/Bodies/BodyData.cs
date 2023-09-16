using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class BodyData
    {
        public int index;
        public double mass;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3d acceleration;
        public MasconData[] masconData;
        public ManuverData[] manuverData;
        public double a;
        public double e;
        public double w;
        public double LAN;
        public double i;
        public double meanAnomaly;
        public double eAnomaly;
        public double trueAnomaly;
        public double T;
        public bool noGravity;

        public BodyData()
        {
        }

        public BodyData(int index, double mass, Vector3d position, Vector3d velocity, MasconData[] masconData)
        {
            this.index = index;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.masconData = masconData;
        }

        public void GetKeplerian(Body centralBody)
        {
            if (centralBody == null) { return; }

            double mu = centralBody.bodyData.mass * Constant.G;

            Vector3d vVec = centralBody.bodyData.velocity - velocity;
            Vector3d rVec = centralBody.bodyData.position - position;

            Vector3d h = Vector3d.Cross(vVec, rVec);

            Vector3d eVec = (Vector3d.Cross(h, vVec) / mu) - (rVec / rVec.magnitude);

            e = eVec.magnitude;

            //e = Mathd.Sqrt(1d - h.sqrMagnitude / mu / a);

            Vector3d n = new Vector3d(-h.x, h.y, 0);

            if (Vector3d.Dot(rVec, vVec) >= 0)
            {
                trueAnomaly = Mathd.Acos(Vector3d.Dot(eVec, rVec) / (eVec.magnitude * rVec.magnitude));
            }
            else
            {
                trueAnomaly = (2 * Mathd.PI) - Mathd.Acos(Vector3d.Dot(eVec, rVec) / (eVec.magnitude * rVec.magnitude));
            }

            i = Mathd.Acos(h.y / h.magnitude) * (180 / Mathd.PI);

            eAnomaly = 2 * Mathd.Acos(Mathd.Tan(trueAnomaly / 2) / Mathd.Sqrt((1 + eVec.magnitude) / (1 - eVec.magnitude)));

            if (n.x >= 0)
            {
                LAN = Mathd.Acos(n.y / n.magnitude);
            }
            else
            {
                LAN = (2 * Mathd.PI) - Mathd.Acos(n.y / n.magnitude);
            }

            if (eVec.z >= 0)
            {
                w = Mathd.Acos(Vector3d.Dot(n, eVec) / n.magnitude * eVec.magnitude);
            }
            else
            {
                w = (2 * Mathd.PI) - Mathd.Acos(Vector3d.Dot(n, eVec) / n.magnitude * eVec.magnitude);
            }

            meanAnomaly = eAnomaly - (eVec.magnitude * Mathd.Sin(eAnomaly));

            a = 1 / ((2 / rVec.magnitude) - (Mathd.Pow(vVec.magnitude, 2) / mu));

            eAnomaly *= Mathd.Rad2Deg;
            meanAnomaly *= Mathd.Rad2Deg;
            trueAnomaly *= Mathd.Rad2Deg;
            LAN *= Mathd.Rad2Deg;
            w *= Mathd.Rad2Deg;

            T = Mathd.Sqrt(4 * (Mathd.PI * Mathd.PI) / mu * (a * a * a));
        }
    }

    [System.Serializable]
    public class MasconData
    {
        public Vector3 position;
        public double density;
        public double radius;
        public double volume;

        public MasconData()
        {
        }
    }
}
