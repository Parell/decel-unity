using UnityEngine;

namespace Decel.Graphics.Planet
{
    /// Restricts a serialized numeric field to a maximum value in the inspector.
    public sealed class MaxAttribute : PropertyAttribute
    {
        public readonly float max;

        public MaxAttribute(float max)
        {
            this.max = max;
        }
    }
}
