using UnityEngine;

namespace Decel
{
    public static class MiscExtensions
    {
        public static T GetTopmostParentComponent<T>(this Transform tr) where T : Component
        {
            T getting = null;
            while (tr.parent != null)
            {
                if (tr.parent.GetComponent<T>() != null)
                {
                    getting = tr.parent.GetComponent<T>();
                }
                tr = tr.parent;
            }
            return getting;
        }
    }
}
