- Keplerian to cartisian
- Stationkeeping
- Spawner
- AI
- Load physics states
- Icosphere seams
- Heightmap, camera heightmap addition editor
- Normalmap generation
- Placement tools https://www.youtube.com/watch?v=Ww12q6HsmJA&t=1476s
- Atmosphere, clouds and rentry
- Finilize dialouge system

You repeat till you finish objective, and given a new objective on the map, and the objective comes to you.

Other villans like the main character, 'corpses in suits' all with crazy personallities and perspectives on the world and reactions, two twins and one twisted hero type.
player should have a lock on his helmet release.

Across the sea of space, the stars are other suns and you still squawnder it.
- Ship shooting in the background
- Fade in audio
If this is human I choose to be something else.
- Glimps of corpse in a suit
- Ship launch
- Into game
- Enemy approches you
- Teaches you controls
- You kill enemy



- Camera movement and shakes
- Scaled space billboard, flares
- Boolean, shatter, deformation
- Sounds: click, close, combat, alert
- Fix trail and line renderers, make into a body that is instanced and use that bodies acceleration to offset positions of lines, keep off then turn off and add to physics system
- Trajectory prediction and ghost outline
- Targeter for missile multi-fire and linear gun











<!-- // -------------------------------------------------------------------------------------------------- Test 1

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