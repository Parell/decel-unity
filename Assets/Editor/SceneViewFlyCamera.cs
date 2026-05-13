using UnityEditor;
using UnityEngine;

namespace Decel.EditorTools
{
    [InitializeOnLoad]
    public static class SceneViewFlyCamera
    {
        const string MenuPath = "Tools/Decel/6DOF SceneView Camera";
        const string PrefsKey = "Decel.SceneViewFlyCamera.Enabled";

        const float MoveSpeed = 10f;
        const float FastMoveMultiplier = 2f;
        const float SpeedScrollStep = 0.15f;
        const float MouseSensitivity = 0.18f;
        const float RollSpeed = 100f;
        const float FreeLookDistance = 0.001f;

        static bool enabled;
        static bool initialized;
        static bool isFlying;
        static bool moveForward;
        static bool moveBackward;
        static bool moveLeft;
        static bool moveRight;
        static bool moveUp;
        static bool moveDown;
        static bool rollLeft;
        static bool rollRight;
        static bool fastMove;
        static Vector3 cameraPosition;
        static Quaternion cameraRotation = Quaternion.identity;
        static float speedScale = 1f;
        static double lastUpdateTime;
        static SceneView flyingSceneView;

        static SceneViewFlyCamera()
        {
            enabled = EditorPrefs.GetBool(PrefsKey, false);
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.update += OnEditorUpdate;
            SetMenuCheck();
        }

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            SetEnabled(!enabled);
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            SetMenuCheck();
            return true;
        }

        static void SetEnabled(bool value)
        {
            if (enabled == value)
            {
                return;
            }

            enabled = value;
            EditorPrefs.SetBool(PrefsKey, enabled);
            SetMenuCheck();
            ResetState();
        }

        static void SetMenuCheck()
        {
            Menu.SetChecked(MenuPath, enabled);
        }

        static void ResetState()
        {
            initialized = false;
            isFlying = false;
            moveForward = false;
            moveBackward = false;
            moveLeft = false;
            moveRight = false;
            moveUp = false;
            moveDown = false;
            rollLeft = false;
            rollRight = false;
            fastMove = false;
            speedScale = 1f;
            lastUpdateTime = 0d;
            flyingSceneView = null;
        }

        static void OnEditorUpdate()
        {
            if (!enabled || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SceneView sceneView = flyingSceneView != null ? flyingSceneView : SceneView.lastActiveSceneView;
            if (sceneView == null)
            {
                return;
            }

            if (!initialized)
            {
                InitializeFromSceneView(sceneView);
            }
            else if (!isFlying)
            {
                SyncFromSceneView(sceneView);
                lastUpdateTime = EditorApplication.timeSinceStartup;
            }

            if (!isFlying)
            {
                return;
            }

            float deltaTime = GetEditorDeltaTime();
            if (deltaTime > 0f)
            {
                ApplyMovement(deltaTime);
                ApplyRoll(deltaTime);
            }

            ApplyToSceneView(sceneView);
            SceneView.RepaintAll();
        }

        static void OnSceneGUI(SceneView sceneView)
        {
            if (!enabled || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            Event evt = Event.current;
            if (evt == null)
            {
                return;
            }

            if (isFlying && evt.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }

            ProcessEvent(sceneView, evt);

            if (evt.type != EventType.Repaint)
            {
                return;
            }

            if (!initialized)
            {
                InitializeFromSceneView(sceneView);
            }
            else if (!isFlying)
            {
                SyncFromSceneView(sceneView);
            }

            if (isFlying)
            {
                ApplyToSceneView(sceneView);
            }
        }

        static void ProcessEvent(SceneView sceneView, Event evt)
        {
            if (evt.type == EventType.MouseDown && evt.button == 1)
            {
                BeginFly(sceneView);
                evt.Use();
                return;
            }

            if (evt.type == EventType.MouseUp && evt.button == 1)
            {
                EndFly();
                evt.Use();
                return;
            }

            if (IsFocusEvent(evt) && sceneView != null && TryFocusSelection(sceneView))
            {
                evt.Use();
                return;
            }

            if (!isFlying)
            {
                return;
            }

            if (evt.type == EventType.MouseDrag && evt.button == 1)
            {
                ApplyMouseRotation(evt.delta);
                evt.Use();
                return;
            }

            if (evt.type == EventType.ScrollWheel)
            {
                ApplySpeedScroll(evt.delta.y);
                evt.Use();
                return;
            }

            if (evt.type == EventType.KeyDown || evt.type == EventType.KeyUp)
            {
                if (SetKeyState(evt.keyCode, evt.type == EventType.KeyDown))
                {
                    evt.Use();
                }
            }
        }

        static bool IsFocusEvent(Event evt)
        {
            if (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.F)
            {
                return true;
            }

            if (evt.type == EventType.ExecuteCommand)
            {
                return evt.commandName == "FrameSelected" || evt.commandName == "FrameSelectedWithLock";
            }

            return false;
        }

        static void BeginFly(SceneView sceneView)
        {
            if (sceneView != null)
            {
                SyncFromSceneView(sceneView);
            }

            isFlying = true;
            flyingSceneView = sceneView;
            ResetMovementState();
            lastUpdateTime = EditorApplication.timeSinceStartup;
        }

        static void EndFly()
        {
            isFlying = false;
            flyingSceneView = null;
            ResetMovementState();
            lastUpdateTime = EditorApplication.timeSinceStartup;
        }

        static bool SetKeyState(KeyCode keyCode, bool isDown)
        {
            switch (keyCode)
            {
                case KeyCode.W:
                    moveForward = isDown;
                    return true;
                case KeyCode.S:
                    moveBackward = isDown;
                    return true;
                case KeyCode.A:
                    moveLeft = isDown;
                    return true;
                case KeyCode.D:
                    moveRight = isDown;
                    return true;
                case KeyCode.E:
                    moveUp = isDown;
                    return true;
                case KeyCode.Q:
                    moveDown = isDown;
                    return true;
                case KeyCode.X:
                    rollLeft = isDown;
                    return true;
                case KeyCode.C:
                    rollRight = isDown;
                    return true;
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                    fastMove = isDown;
                    return true;
                default:
                    return false;
            }
        }

        static void ApplyMouseRotation(Vector2 delta)
        {
            if (delta.sqrMagnitude <= Mathf.Epsilon)
            {
                return;
            }

            float yaw = delta.x * MouseSensitivity;
            float pitch = delta.y * MouseSensitivity;

            cameraRotation = Quaternion.AngleAxis(yaw, cameraRotation * Vector3.up) * cameraRotation;
            cameraRotation = Quaternion.AngleAxis(pitch, cameraRotation * Vector3.right) * cameraRotation;
        }

        static void ApplySpeedScroll(float scrollDelta)
        {
            if (Mathf.Approximately(scrollDelta, 0f))
            {
                return;
            }

            speedScale = Mathf.Max(0.25f, speedScale * (1f - scrollDelta * SpeedScrollStep));
        }

        static float GetEditorDeltaTime()
        {
            double now = EditorApplication.timeSinceStartup;
            float deltaTime = lastUpdateTime > 0d ? Mathf.Max(0f, (float)(now - lastUpdateTime)) : 0f;
            lastUpdateTime = now;
            return deltaTime;
        }

        static void ResetMovementState()
        {
            moveForward = false;
            moveBackward = false;
            moveLeft = false;
            moveRight = false;
            moveUp = false;
            moveDown = false;
            rollLeft = false;
            rollRight = false;
            fastMove = false;
        }

        static void InitializeFromSceneView(SceneView sceneView)
        {
            SyncFromSceneView(sceneView);
            initialized = true;
        }

        static void SyncFromSceneView(SceneView sceneView)
        {
            if (sceneView == null)
            {
                return;
            }

            cameraRotation = sceneView.rotation;
            float distance = Mathf.Max(FreeLookDistance, sceneView.size);
            cameraPosition = sceneView.pivot - cameraRotation * Vector3.forward * distance;
        }

        static void ApplyMovement(float deltaTime)
        {
            Vector3 movement = Vector3.zero;

            if (moveForward)
            {
                movement += cameraRotation * Vector3.forward;
            }

            if (moveBackward)
            {
                movement -= cameraRotation * Vector3.forward;
            }

            if (moveRight)
            {
                movement += cameraRotation * Vector3.right;
            }

            if (moveLeft)
            {
                movement -= cameraRotation * Vector3.right;
            }

            if (moveUp)
            {
                movement += cameraRotation * Vector3.up;
            }

            if (moveDown)
            {
                movement -= cameraRotation * Vector3.up;
            }

            if (movement.sqrMagnitude <= Mathf.Epsilon)
            {
                return;
            }

            float baseSpeed = MoveSpeed * speedScale * (fastMove ? FastMoveMultiplier : 1f);
            cameraPosition += movement.normalized * baseSpeed * deltaTime;
        }

        static void ApplyRoll(float deltaTime)
        {
            float rollDelta = 0f;

            if (rollLeft)
            {
                rollDelta += RollSpeed * deltaTime;
            }

            if (rollRight)
            {
                rollDelta -= RollSpeed * deltaTime;
            }

            if (Mathf.Approximately(rollDelta, 0f))
            {
                return;
            }

            cameraRotation = Quaternion.AngleAxis(rollDelta, cameraRotation * Vector3.forward) * cameraRotation;
        }

        static bool TryFocusSelection(SceneView sceneView)
        {
            if (!TryGetSelectionCenter(out Vector3 center))
            {
                return false;
            }

            BeginFly(sceneView);
            float focusDistance = Mathf.Max(FreeLookDistance, sceneView.size);
            cameraPosition = center - cameraRotation * Vector3.forward * focusDistance;
            ApplyToSceneView(sceneView);
            return true;
        }

        static bool TryGetSelectionCenter(out Vector3 center)
        {
            Transform[] selected = Selection.transforms;
            center = default;

            if (selected == null || selected.Length == 0)
            {
                return false;
            }

            bool hasCenter = false;
            Bounds bounds = default;

            for (int i = 0; i < selected.Length; i++)
            {
                Transform transform = selected[i];
                if (transform == null)
                {
                    continue;
                }

                Renderer[] renderers = transform.GetComponentsInChildren<Renderer>(true);
                for (int j = 0; j < renderers.Length; j++)
                {
                    Renderer renderer = renderers[j];
                    if (renderer == null)
                    {
                        continue;
                    }

                    if (!hasCenter)
                    {
                        bounds = renderer.bounds;
                        hasCenter = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }

                Collider[] colliders = transform.GetComponentsInChildren<Collider>(true);
                for (int j = 0; j < colliders.Length; j++)
                {
                    Collider collider = colliders[j];
                    if (collider == null)
                    {
                        continue;
                    }

                    if (!hasCenter)
                    {
                        bounds = collider.bounds;
                        hasCenter = true;
                    }
                    else
                    {
                        bounds.Encapsulate(collider.bounds);
                    }
                }

                if (!hasCenter)
                {
                    bounds = new Bounds(transform.position, Vector3.one);
                    hasCenter = true;
                }
                else
                {
                    bounds.Encapsulate(transform.position);
                }
            }

            if (!hasCenter)
            {
                return false;
            }

            center = bounds.center;
            return true;
        }

        static void ApplyToSceneView(SceneView sceneView)
        {
            Vector3 pivot = cameraPosition + cameraRotation * Vector3.forward * FreeLookDistance;
            sceneView.LookAtDirect(pivot, cameraRotation, FreeLookDistance);
        }
    }
}
