using System;
using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Body))]
    public class Mover : MonoBehaviour
    {
        public ThrusterParameters controlThruster;
        public ThrusterParameters mainThruster;
        public Vector3 translation;
        public bool mainEngine;
        [SerializeField] private Gains rotationGains;
        [SerializeField] private Quaternion rotation;
        public Quaternion targetRotation;
        public Vector3 force;
        public Vector3 torque;
        public Vector3 acceleration;
        private Vector3 lastVelocity;
        private Body body;
        private new Rigidbody rigidbody;
        private Thruster[] thrusters;

        private void Start()
        {
            body = GetComponent<Body>();
            rigidbody = body.rigidbody;
            thrusters = GetComponentsInChildren<Thruster>();
            controlThruster.Calculate(body.bodyData.mass);
            mainThruster.Calculate(body.bodyData.mass);

            targetRotation = transform.rotation;

            rotationGains.kp = 6f * rotationGains.frequency * (6f * rotationGains.frequency) * 0.25f;
            rotationGains.kd = 4.5f * rotationGains.frequency * rotationGains.damping;
        }

        private void FixedUpdate()
        {
            force = Vector3.zero;
            rotation = rigidbody.rotation;

            acceleration = (rigidbody.velocity - lastVelocity) / Time.fixedDeltaTime;
            lastVelocity = rigidbody.velocity;

            RotationPID();

            rigidbody.AddTorque(torque);

            force += translation * controlThruster.force;
            if (mainEngine == true)
            {
                force += Vector3.forward * mainThruster.force;
            }

            body.AddForce(transform.TransformVector(force));

            // float[,] B = new float[3, 1];

            // B[0, 0] = force.x;
            // B[1, 0] = force.y;
            // B[2, 0] = force.z;

            // float[,] A = new float[3, thrusters.Length];

            // for (int i = 0; i < thrusters.Length; i++)
            // {
            //     A[0, i] = thrusters[i].force.x;
            //     A[1, i] = thrusters[i].force.y;
            //     A[2, i] = thrusters[i].force.z;
            //     // A[3, i] = thrusters[i].torque.x;
            //     // A[4, i] = thrusters[i].torque.y;
            //     // A[5, i] = thrusters[i].torque.z;
            // }

            // float[,] TransposeMatrix(float[,] matrix)
            // {
            //     int rows = A.GetLength(0);
            //     int columns = A.GetLength(1);

            //     float[,] resultingMatrix = new float[columns, rows];

            //     for (int i = 0; i < rows; i++)
            //     {
            //         for (int j = 0; j < columns; j++)
            //         {
            //             resultingMatrix[j, i] = A[i, j];
            //         }
            //     }

            //     return resultingMatrix;
            // }

            // float[,] MultiplyMatrix(float[,] A, float[,] B)
            // {
            //     int rA = A.GetLength(0);
            //     int cA = A.GetLength(1);
            //     int rB = B.GetLength(0);
            //     int cB = B.GetLength(1);

            //     if (cA != rB)
            //     {
            //         Console.WriteLine("Matrixes can't be multiplied!!");
            //         return null;
            //     }
            //     else
            //     {
            //         float temp;
            //         float[,] resultingMatrix = new float[rA, cB];

            //         for (int i = 0; i < rA; i++)
            //         {
            //             for (int j = 0; j < cB; j++)
            //             {
            //                 temp = 0;
            //                 for (int k = 0; k < cA; k++)
            //                 {
            //                     temp += A[i, k] * B[k, j];
            //                 }
            //                 resultingMatrix[i, j] = temp;
            //             }
            //         }

            //         return resultingMatrix;
            //     }
            // }

            // float[,] AugmentMatrixColumnWise(float[,] A, float[,] B)
            // {
            //     int rowsA = A.GetLength(0);
            //     int columnsA = A.GetLength(1);
            //     int rowsB = B.GetLength(0);
            //     int columnsB = B.GetLength(1);

            //     if (rowsA != rowsB)
            //     {
            //         Debug.Log("Matrix instances cannot be joined as they don't have the same number of rows.");
            //     }

            //     if (columnsB != 1)
            //     {
            //         Debug.Log("Constant matrix column is bigger then 1");
            //     }

            //     float[,] resultingMatrix = new float[rowsA, columnsA + columnsB];

            //     for (int i = 0; i < rowsA; i++)
            //     {
            //         for (int j = 0; j < columnsA + columnsB; j++)
            //         {
            //             if (j == columnsA)
            //             {
            //                 resultingMatrix[i, j] = B[i, 0];
            //             }
            //             else
            //             {
            //                 resultingMatrix[i, j] = A[i, j];
            //             }
            //         }
            //     }
            //     return resultingMatrix;
            // }

            // float[,] rref(float[,] matrix)
            // {
            //     int lead = 0, rowCount = matrix.GetLength(0), columnCount = matrix.GetLength(1);
            //     for (int r = 0; r < rowCount; r++)
            //     {
            //         if (columnCount <= lead) { break; }
            //         int i = r;
            //         while (matrix[i, lead] == 0)
            //         {
            //             i++;
            //             if (i == rowCount)
            //             {
            //                 i = r;
            //                 lead++;
            //                 if (columnCount == lead)
            //                 {
            //                     lead--;
            //                     break;
            //                 }
            //             }
            //         }
            //         for (int j = 0; j < columnCount; j++)
            //         {
            //             float temp = matrix[r, j];
            //             matrix[r, j] = matrix[i, j];
            //             matrix[i, j] = temp;
            //         }

            //         float div = matrix[r, lead];
            //         if (div != 0)
            //         {
            //             for (int j = 0; j < columnCount; j++)
            //             {
            //                 matrix[r, j] /= div;
            //             }
            //         }

            //         for (int j = 0; j < rowCount; j++)
            //         {
            //             if (j != r)
            //             {
            //                 float sub = matrix[j, lead];
            //                 for (int k = 0; k < columnCount; k++)
            //                 {
            //                     matrix[j, k] -= sub * matrix[r, k];
            //                 }
            //             }
            //         }
            //         lead++;
            //     }
            //     return matrix;
            // }

            // float[,] transposedA = TransposeMatrix(A);

            // float[,] transposedAA = MultiplyMatrix(transposedA, A);

            // float[,] transposedAB = MultiplyMatrix(transposedA, B);

            // float[,] augmentedAB = AugmentMatrixColumnWise(transposedAA, transposedAB);

            // var output = rref(augmentedAB);

            // Debug.Log("\n" + output[0, 0] + " " + output[0, 1] + " " + output[0, 2] + " | " + output[1, 0] + " " + output[1, 1] + " " + output[1, 2]);

            //Debug.Log(output.GetLength(0) + " " + output.GetLength(1));

            // for (int j = 0; j < thrusters.Length; j++)
            // {
            //     if (output[j, output.GetLength(1) - 1] > 0)
            //     {
            //         thrusters[j].StartThruster();
            //     }
            //     else
            //     {
            //         thrusters[j].StopThruster();
            //     }
            // }
        }

        private void RotationPID()
        {
            Quaternion wantedRotation = targetRotation * Quaternion.Inverse(rotation);
            if (wantedRotation.w < 0)
            {
                wantedRotation.x = -wantedRotation.x;
                wantedRotation.y = -wantedRotation.y;
                wantedRotation.z = -wantedRotation.z;
                wantedRotation.w = -wantedRotation.w;
            }

            Vector3 rotationDirection;
            float rotationMagnitude;
            wantedRotation.ToAngleAxis(out rotationMagnitude, out rotationDirection);
            rotationDirection.Normalize();
            rotationDirection *= Mathf.Deg2Rad;

            torque = (rotationGains.kp * rotationDirection * rotationMagnitude) - (rotationGains.kd * rigidbody.angularVelocity);
            Quaternion inertiaWorldRotation = rigidbody.inertiaTensorRotation * rotation;
            torque = Quaternion.Inverse(inertiaWorldRotation) * torque;
            torque.Scale(rigidbody.inertiaTensor);
            torque = inertiaWorldRotation * torque;
        }
    }

    [System.Serializable]
    public class Gains
    {
        public float kp, kd, ki, frequency = 1, damping = 1;
    }

    [System.Serializable]
    public class ThrusterParameters
    {
        public float isp = 1;
        public float acceleration;
        public float massFlowRate;
        public float force;

        public void Calculate(double vesselMass)
        {
            massFlowRate = acceleration * (float)vesselMass / (isp * Constant.G0);
            force = massFlowRate * isp * Constant.G0;
        }
    }
}
