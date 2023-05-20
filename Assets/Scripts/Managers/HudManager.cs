using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HudManager : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Text timeText;
    [SerializeField] private Text timeScaleText;
    [SerializeField] private Text velocityText;
    [SerializeField] private Text accelerationText;
    [SerializeField] private Text totalMassText;
    private float updateTimer;
    private float updateInterval = 0.5f;
    private Body playerBody;
    private Mover playerMover;

    private void Start()
    {
        updateTimer = updateInterval;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Update()
    {
        if (SceneManager.CurrentScene != 2 || !playerTransform) { return; }

        timeText.text = PhysicsManager.ConvertTimeToString(PhysicsManager.CurrentTime);
        timeScaleText.text = PhysicsManager.TimeScale.ToString() + "x";

        velocityText.text = playerBody.bodyData.velocity.magnitude.ToString("#,##0.0") + " m/s";
        accelerationText.text = (playerBody.bodyData.acceleration.magnitude + playerMover.thrustAcceleration.magnitude).ToString("#,##0.0") + " m/s^2";

        updateTimer -= Time.deltaTime;
        if (updateTimer <= 0)
        {
            UpdateUI();
            updateTimer = updateInterval;
        }
    }

    private void UpdateUI()
    {
        totalMassText.text = $"{playerBody.bodyData.mass:n0}" + " kg";
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneManager.CurrentScene == 2)
        {
            playerTransform = GameObject.FindWithTag("Player").transform;
            playerBody = playerTransform.GetComponent<Body>();
            playerMover = playerTransform.GetComponent<Mover>();
            CursorManager.instance.LockState(true);
        }
    }
}
