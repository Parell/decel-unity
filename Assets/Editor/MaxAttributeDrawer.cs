using UnityEditor;
using UnityEngine;

namespace Decel.Graphics.Planet
{
    [CustomPropertyDrawer(typeof(MaxAttribute))]
    public sealed class MaxAttributeDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            MaxAttribute maxAttribute = (MaxAttribute)attribute;
            EditorGUI.PropertyField(position, property, label);

            if (property.propertyType == SerializedPropertyType.Integer)
                property.intValue = Mathf.Min(property.intValue, Mathf.RoundToInt(maxAttribute.max));
            else if (property.propertyType == SerializedPropertyType.Float)
                property.floatValue = Mathf.Min(property.floatValue, maxAttribute.max);
        }
    }
}
