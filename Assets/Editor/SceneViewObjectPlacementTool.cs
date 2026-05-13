using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Decel.EditorTools
{
    [EditorTool("Placement Tool")]
    public sealed class SceneViewObjectPlacementTool : EditorTool
    {
        private enum AlignmentMode
        {
            SurfaceNormal = 0,
            GravityVector = 1,
        }

        private const string ModePrefsKey = "Decel.SceneViewPlacementTool.AlignmentMode";
        private static readonly Rect OverlayRect = new Rect(10f, 10f, 360f, 100f);

        private static AlignmentMode alignmentMode = AlignmentMode.SurfaceNormal;
        private static bool hasMousePosition;
        private static Vector2 lastMousePosition;

        public override GUIContent toolbarIcon
        {
            get
            {
                return new GUIContent
                {
                    image = EditorGUIUtility.IconContent("MoveTool").image,
                    tooltip = "Placement Tool",
                };
            }
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SceneView sceneView = window as SceneView;
            if (sceneView == null)
            {
                return;
            }

            LoadState();

            Event evt = Event.current;
            if (evt == null)
            {
                return;
            }

            DrawOverlay();

            if (evt.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }

            if (evt.type == EventType.MouseMove || evt.type == EventType.MouseDrag || evt.type == EventType.MouseDown)
            {
                lastMousePosition = evt.mousePosition;
                hasMousePosition = true;
                sceneView.Repaint();
            }

            if (evt.type == EventType.MouseDown && evt.button == 0 && !OverlayRect.Contains(evt.mousePosition))
            {
                TryPlaceSelectionAtCursor();
                evt.Use();
                return;
            }

            if (evt.type == EventType.Repaint)
            {
                DrawPreview();
            }
        }

        private static void LoadState()
        {
            alignmentMode = (AlignmentMode)EditorPrefs.GetInt(ModePrefsKey, (int)AlignmentMode.SurfaceNormal);
        }

        private static void SaveState()
        {
            EditorPrefs.SetInt(ModePrefsKey, (int)alignmentMode);
        }

        private static void DrawOverlay()
        {
            Handles.BeginGUI();

            GUILayout.BeginArea(OverlayRect, EditorStyles.helpBox);
            GUILayout.Label("Placement Tool", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            alignmentMode = (AlignmentMode)GUILayout.Toolbar((int)alignmentMode, new[] { "Surface", "Gravity" });
            if (EditorGUI.EndChangeCheck())
            {
                SaveState();
            }

            GUILayout.Label("LMB place selected objects at the cursor hit point.");

            if (Selection.transforms == null || Selection.transforms.Length == 0)
            {
                GUILayout.Label("Select one or more scene objects first.");
            }

            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private static void DrawPreview()
        {
            if (!hasMousePosition)
            {
                return;
            }

            Transform[] roots = GetPlacementRoots();
            if (roots.Length == 0)
            {
                return;
            }

            if (!TryGetSceneHit(lastMousePosition, roots, out RaycastHit hit))
            {
                return;
            }

            Vector3 targetNormal = GetTargetNormal(hit);
            Quaternion referenceRotation = roots[0].rotation;
            Quaternion targetRotation = BuildPreviewArrowRotation(referenceRotation, targetNormal);
            float handleSize = HandleUtility.GetHandleSize(hit.point) * 0.25f;

            Handles.color = alignmentMode == AlignmentMode.SurfaceNormal
                ? new Color(0.2f, 0.8f, 1f, 1f)
                : new Color(0.3f, 1f, 0.5f, 1f);

            Handles.DrawWireDisc(hit.point, targetNormal, handleSize);
            Handles.ArrowHandleCap(0, hit.point, targetRotation, handleSize * 1.5f, EventType.Repaint);
        }

        private static void TryPlaceSelectionAtCursor()
        {
            Transform[] roots = GetPlacementRoots();
            if (roots.Length == 0)
            {
                return;
            }

            if (!hasMousePosition)
            {
                return;
            }

            if (!TryGetSceneHit(lastMousePosition, roots, out RaycastHit hit))
            {
                return;
            }

            if (!TryGetSelectionCenter(roots, out Vector3 pivot))
            {
                pivot = roots[0].position;
            }

            Vector3 targetNormal = GetTargetNormal(hit);
            Quaternion referenceRotation = roots[0].rotation;
            Quaternion targetRotation = BuildTargetRotation(referenceRotation, targetNormal);
            Quaternion rotationDelta = targetRotation * Quaternion.Inverse(referenceRotation);

            Vector3[] startPositions = new Vector3[roots.Length];
            Quaternion[] startRotations = new Quaternion[roots.Length];
            for (int i = 0; i < roots.Length; i++)
            {
                startPositions[i] = roots[i].position;
                startRotations[i] = roots[i].rotation;
            }

            string undoName = "Place Selected Objects";
            Undo.SetCurrentGroupName(undoName);
            int undoGroup = Undo.GetCurrentGroup();
            Undo.RecordObjects(roots, undoName);

            for (int i = 0; i < roots.Length; i++)
            {
                Vector3 offset = startPositions[i] - pivot;
                Vector3 newPosition = hit.point + (rotationDelta * offset);
                Quaternion newRotation = rotationDelta * startRotations[i];
                roots[i].SetPositionAndRotation(newPosition, newRotation);
                EditorSceneManager.MarkSceneDirty(roots[i].gameObject.scene);
            }

            Undo.CollapseUndoOperations(undoGroup);
            SaveState();
            SceneView.RepaintAll();
        }

        private static Vector3 GetTargetNormal(RaycastHit hit)
        {
            if (alignmentMode == AlignmentMode.GravityVector)
            {
                if (TryGetSceneGravityNormal(hit.point, out Vector3 gravityNormal))
                {
                    return gravityNormal;
                }

                return Vector3.up;
            }

            return hit.normal.sqrMagnitude > 1e-6f ? hit.normal.normalized : Vector3.up;
        }

        private static bool TryGetSceneGravityNormal(Vector3 samplePosition, out Vector3 gravityNormal)
        {
            gravityNormal = Vector3.up;

            Body[] bodies = FindObjectsOfType<Body>();
            if (bodies == null || bodies.Length == 0)
            {
                return false;
            }

            Vector3 acceleration = Vector3.zero;
            bool foundSource = false;

            for (int i = 0; i < bodies.Length; i++)
            {
                Body body = bodies[i];
                if (body == null)
                {
                    continue;
                }

                if (body.bodyData.mass < Constant.MassThreshold)
                {
                    continue;
                }

                Vector3 bodyPosition = body.rb != null ? body.rb.position : body.transform.position;
                Vector3 offset = bodyPosition - samplePosition;
                float distanceSqr = offset.sqrMagnitude;
                if (distanceSqr < 1e-6f)
                {
                    continue;
                }

                acceleration += offset.normalized * (float)(Constant.G * body.bodyData.mass / distanceSqr);
                foundSource = true;
            }

            if (!foundSource || acceleration.sqrMagnitude < 1e-10f)
            {
                return false;
            }

            gravityNormal = (-acceleration).normalized;
            return true;
        }

        private static Quaternion BuildTargetRotation(Quaternion referenceRotation, Vector3 targetNormal)
        {
            Vector3 safeNormal = targetNormal.sqrMagnitude > 1e-6f ? targetNormal.normalized : Vector3.up;
            Vector3 referenceUp = referenceRotation * Vector3.up;
            Quaternion alignedRotation = Quaternion.FromToRotation(referenceUp, safeNormal) * referenceRotation;

            Vector3 forward = Vector3.ProjectOnPlane(alignedRotation * Vector3.forward, safeNormal);
            if (forward.sqrMagnitude <= 1e-6f)
            {
                return alignedRotation;
            }

            return Quaternion.LookRotation(forward.normalized, safeNormal);
        }

        private static Quaternion BuildPreviewArrowRotation(Quaternion referenceRotation, Vector3 targetNormal)
        {
            Vector3 safeNormal = targetNormal.sqrMagnitude > 1e-6f ? targetNormal.normalized : Vector3.up;
            Vector3 referenceForward = referenceRotation * Vector3.forward;
            Vector3 previewUp = Vector3.ProjectOnPlane(referenceForward, safeNormal);

            if (previewUp.sqrMagnitude <= 1e-6f)
            {
                previewUp = Vector3.ProjectOnPlane(referenceRotation * Vector3.up, safeNormal);
            }

            if (previewUp.sqrMagnitude <= 1e-6f)
            {
                previewUp = Vector3.Cross(safeNormal, Vector3.right);
            }

            if (previewUp.sqrMagnitude <= 1e-6f)
            {
                previewUp = Vector3.Cross(safeNormal, Vector3.up);
            }

            if (previewUp.sqrMagnitude <= 1e-6f)
            {
                return Quaternion.LookRotation(safeNormal, Vector3.up);
            }

            return Quaternion.LookRotation(safeNormal, previewUp.normalized);
        }

        private static bool TryGetSceneHit(Vector2 mousePosition, Transform[] roots, out RaycastHit bestHit)
        {
            bestHit = default;

            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
            RaycastHit[] hits = Physics.RaycastAll(ray, Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
            {
                return false;
            }

            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));

            HashSet<Transform> rootSet = new HashSet<Transform>(roots);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (IsUnderSelectedRoot(hit.collider.transform, rootSet))
                {
                    continue;
                }

                bestHit = hit;
                return true;
            }

            return false;
        }

        private static bool IsUnderSelectedRoot(Transform candidate, HashSet<Transform> roots)
        {
            Transform current = candidate;
            while (current != null)
            {
                if (roots.Contains(current))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private static Transform[] GetPlacementRoots()
        {
            Transform[] selected = Selection.transforms;
            if (selected == null || selected.Length == 0)
            {
                return Array.Empty<Transform>();
            }

            HashSet<Transform> selectedSet = new HashSet<Transform>(selected);
            List<Transform> roots = new List<Transform>(selected.Length);

            for (int i = 0; i < selected.Length; i++)
            {
                Transform transform = selected[i];
                if (transform == null)
                {
                    continue;
                }

                if (HasSelectedAncestor(transform, selectedSet))
                {
                    continue;
                }

                roots.Add(transform);
            }

            return roots.ToArray();
        }

        private static bool HasSelectedAncestor(Transform transform, HashSet<Transform> selectedSet)
        {
            Transform current = transform.parent;
            while (current != null)
            {
                if (selectedSet.Contains(current))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private static bool TryGetSelectionCenter(Transform[] roots, out Vector3 center)
        {
            center = default;
            if (roots == null || roots.Length == 0)
            {
                return false;
            }

            bool hasBounds = false;
            Bounds bounds = default;

            for (int i = 0; i < roots.Length; i++)
            {
                Transform root = roots[i];
                if (root == null)
                {
                    continue;
                }

                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                for (int j = 0; j < renderers.Length; j++)
                {
                    Renderer renderer = renderers[j];
                    if (renderer == null)
                    {
                        continue;
                    }

                    if (!hasBounds)
                    {
                        bounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }

                Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
                for (int j = 0; j < colliders.Length; j++)
                {
                    Collider collider = colliders[j];
                    if (collider == null)
                    {
                        continue;
                    }

                    if (!hasBounds)
                    {
                        bounds = collider.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(collider.bounds);
                    }
                }

                if (!hasBounds)
                {
                    bounds = new Bounds(root.position, Vector3.one);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(root.position);
                }
            }

            if (!hasBounds)
            {
                return false;
            }

            center = bounds.center;
            return true;
        }
    }
}
