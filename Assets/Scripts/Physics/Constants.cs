using UnityEngine;

public class Constants
{
    public const float G = 6.67e-11f;
    public const float G0 = 10f;
    public const float SCALE = 0.001f;

    public static (Vector3d, Vector3d) Integrate(int index, BodyData[] bodyData, float stepSize)
    {
        Vector3d Gravity(Vector3d position)
        {
            var acceleration = Vector3d.zero;

            for (int i = 0; i < bodyData.Length; i++)
            {
                if (i == index) { continue; }

                var r = bodyData[i].position - position;

                acceleration += r * (G * bodyData[i].mass) / Mathd.Pow(r.magnitude, 3);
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
