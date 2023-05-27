using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HudManager : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Text timeText;
    [SerializeField] private Text timeScaleText;
    [SerializeField] private int timeIndex;
    [SerializeField] private int[] timeScales;
    [SerializeField] private Text velocityText;
    [SerializeField] private Text accelerationText;
    [SerializeField] private Text totalMassText;
    [SerializeField] private Text targetText;
    private float updateTimer;
    private float updateInterval = 0.2f;
    private Body playerBody;
    private Mover playerMover;
    private Vessel playerVessel;

    private void Start()
    {
        updateTimer = updateInterval;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneManager.CurrentScene == 2)
        {
            playerTransform = GameObject.FindWithTag("Player").transform;
            playerBody = playerTransform.GetComponent<Body>();
            playerMover = playerTransform.GetComponent<Mover>();
            playerVessel = playerTransform.GetComponent<Vessel>();
            CursorManager.instance.LockState(true);
        }
    }

    private void Update()
    {
        if (SceneManager.CurrentScene != 2 || !playerTransform) { return; }

        timeText.text = PhysicsManager.ConvertTimeToString(PhysicsManager.CurrentTime);
        timeScaleText.text = PhysicsManager.TimeScale.ToString() + "x";

        velocityText.text = playerBody.bodyData.velocity.magnitude.ToString("#,##0.0") + " m/s";
        accelerationText.text = (playerBody.bodyData.acceleration.magnitude + playerBody.bodyData.acceleration.magnitude).ToString("#,##0.0") + " m/s^2";

        updateTimer -= Time.deltaTime;
        if (updateTimer <= 0)
        {
            UpdateUI();
            updateTimer = updateInterval;
        }

        if (PhysicsManager.instance != null && StateManager.instance != null)
        {
            if (StateManager.LowPhysics)
            {
                timeIndex = 0;
            }

            var maxTimeIndex = timeScales.Length - 1;
            if (StateManager.instance)
            {

            }
            if (Input.GetKeyUp(KeyCode.Period))
            {
                if (timeIndex == maxTimeIndex)
                {
                }
                else
                {
                    timeIndex++;
                }
            }
            else if (Input.GetKeyUp(KeyCode.Comma))
            {
                if (timeIndex == 0)
                {
                }
                else
                {
                    timeIndex--;
                }
            }
            else if (Input.GetKeyUp(KeyCode.Slash))
            {
                timeIndex = 0;
            }

            PhysicsManager.TimeScale = timeScales[timeIndex];
        }
    }

    private void UpdateUI()
    {
        totalMassText.text = $"{playerBody.bodyData.mass:n0}" + " kg";
        //throttleLockText.text = playerVessel.lockThrottle ? "ON" : "OFF";
        //string attitudeStateString;
        //if (playerVessel.retrogradeAttitude)
        //{
        //    attitudeStateString = "RETROGRADE";
        //}
        //else if (playerVessel.maneuverAttitude)
        //{
        //    attitudeStateString = "MANEUVER";
        //}
        //else
        //{
        //    attitudeStateString = "PROGRADE";
        //}
        //attitudeModeText.text = attitudeStateString;
    }
}
