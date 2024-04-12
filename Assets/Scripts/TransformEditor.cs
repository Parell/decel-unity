using UnityEditor;
using UnityEngine;

namespace Decel
{
    [CustomEditor(typeof(Transform))]
    public class TransformEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            Transform myTarget = (Transform)target;

            myTarget.position = EditorGUILayout.Vector3Field("Position", myTarget.position);
            myTarget.eulerAngles = EditorGUILayout.Vector3Field("Rotation", myTarget.eulerAngles);
            myTarget.localScale = EditorGUILayout.Vector3Field("Scale", myTarget.localScale);
        }

        //https://learn.unity.com/tutorial/editor-scripting#5c7f8528edbc2a002053b5fa
        // button stick to ground
        // button align to normal
        // raycast to surface
    }
}