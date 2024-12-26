using UnityEngine;

namespace Decel
{
    // [System.Serializable]
    // public struct Triangle
    // {
    //     public uint index;
    //     public ushort compressed;
    //     public Vector3 v1, v2, v3;

    //     public Triangle(uint index, ushort compressed, Vector3 v1, Vector3 v2, Vector3 v3)
    //     {
    //         this.index = index;
    //         this.compressed = compressed;
    //         this.v1 = v1;
    //         this.v2 = v2;
    //         this.v3 = v3;
    //     }

    //     public (Vector3, Vector3) GetEdge(int edge)
    //     {
    //         if (edge == 0)
    //         {
    //             return (v1, v2);
    //         }
    //         else if (edge == 1)
    //         {
    //             return (v2, v3);
    //         }
    //         else
    //         {
    //             return (v3, v1);
    //         }
    //     }

    //     public static ushort Pack(byte depth, bool active, bool visible)
    //     {
    //         ushort packedData = depth; // Store the byte
    //         if (active) packedData |= 1 << 8; // Set bit 8 if active is true
    //         if (visible) packedData |= 1 << 9; // Set bit 9 if visible is true
    //         return packedData;
    //     }

    //     public static ushort PackDepth(byte depth, ushort packedData)
    //     {
    //         bool active = (packedData & (1 << 8)) != 0;
    //         bool visible = (packedData & (1 << 9)) != 0;

    //         return Pack(depth, active, visible);
    //     }

    //     public static ushort PackActive(bool active, ushort packedData)
    //     {
    //         byte depth = (byte)(packedData & 0xFF);
    //         bool visible = (packedData & (1 << 9)) != 0;

    //         return Pack(depth, active, visible);
    //     }

    //     public static ushort PackVisible(bool visible, ushort packedData)
    //     {
    //         byte depth = (byte)(packedData & 0xFF);
    //         bool active = (packedData & (1 << 8)) != 0;

    //         return Pack(depth, active, visible);
    //     }

    //     public static (byte depth, bool active, bool visible) Unpack(ushort packedData)
    //     {
    //         byte depth = (byte)(packedData & 0xFF); // Extract bits 0-7
    //         bool active = (packedData & (1 << 8)) != 0; // Check bit 8
    //         bool visible = (packedData & (1 << 9)) != 0; // Check bit 9
    //         return (depth, active, visible);
    //     }

    //     public static byte UnpackDepth(ushort packedData)
    //     {
    //         return (byte)(packedData & 0xFF); // Extract bits 0-7
    //     }

    //     public static bool UnpackActive(ushort packedData)
    //     {
    //         return (packedData & (1 << 8)) != 0; // Check bit 8
    //     }

    //     public static bool UnpackVisible(ushort packedData)
    //     {
    //         return (packedData & (1 << 9)) != 0; // Check bit 9
    //     }
    // }

    // public class Triangle
    // {
    //     public int[] Vertices;   // Indices of the 3 vertices
    //     public int Bitmask;      // 3 bits representing neighbors: 0b000 (no neighbors), 0b111 (all edges have neighbors)

    //     public Triangle(int v0, int v1, int v2)
    //     {
    //         Vertices = new int[] { v0, v1, v2 };
    //         Bitmask = 0; // No neighbors initially
    //     }

    //     // Get edge vertices (v0, v1), (v1, v2), or (v2, v0)
    //     public (int, int) GetEdge(int index)
    //     {
    //         return (Vertices[index], Vertices[(index + 1) % 3]);
    //     }
    // }
}
