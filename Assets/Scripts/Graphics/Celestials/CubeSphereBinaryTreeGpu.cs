using UnityEngine;

namespace Decel
{
    /// <summary>
    /// GPU migration seam for the CBT implementation. It intentionally keeps
    /// the current sparse CBT behavior unchanged; future compute-shader work
    /// can replace this component without changing scene-level ownership.
    /// </summary>
    public class CubeSphereBinaryTreeGpu : CubeSphereBinaryTree
    {
    }
}
