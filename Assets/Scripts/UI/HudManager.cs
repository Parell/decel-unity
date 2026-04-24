using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class HudManager : MonoBehaviour
    {
        public static HudManager Instance { get; private set; }

        [SerializeField] private int refreshRate = 2;
        [SerializeField] private Text velocityText;
        [SerializeField] private Text timeScaleText;
        [SerializeField] private Text referenceFrameText;
        [SerializeField] private Text referenceNameText;
        [SerializeField] private GameObject retrogradeLock;
        [SerializeField] private Text TempatureText;
        [SerializeField] private Slider tempatureSlider;
        [SerializeField] private Slider fuelSlider;
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private Text dialogueNameText;
        [SerializeField] private Text dialogueText;
        [SerializeField] private Text dialogueHintText;
        private Damageable damageable;
        private Body mainBody;
        private string textData;
        private int index;
        private int selectedBodyIndex = -1;
        private float selectionTimer;
        private float selectionRefreshTime = 0.25f;
        private List<(Body body, string name)> referenceData;

        public GameObject DialoguePanel { get { return dialoguePanel; } }
        public Text DialogueNameText { get { return dialogueNameText; } }
        public Text DialogueText { get { return dialogueText; } }
        public Text DialogueHintText { get { return dialogueHintText; } }
        public bool HasDialogueUI
        {
            get { return dialoguePanel != null && dialogueNameText != null && dialogueText != null && dialogueHintText != null; }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!PhysicsManager.Instance || !PredictionManager.Instance) { return; }

            mainBody = PhysicsManager.mainBody;

            if (Time.frameCount % refreshRate == 0)
            {
                retrogradeLock.SetActive(PhysicsManager.mainBody.GetComponent<Vessel>().retrograde);

                if (PredictionManager.Instance.referenceFrameBody)
                {
                    float velocity = MathExtentions.FastMagnitude((Vector3)(PredictionManager.Instance.referenceFrameBody.bodyData.velocity - mainBody.bodyData.velocity));

                    timeScaleText.text = "TIME " + PhysicsManager.timeScale.ToString("###0.0");

                    if (velocity >= 1000) { velocityText.text = (velocity / 1000).ToString("###0.00 km/s"); }
                    else { velocityText.text = velocity.ToString("###0.0 m/s"); }
                }

            }

            UpdateSelectionScreen();
        }

        private void UpdateSelectionScreen()
        {
            void FindReferenceBodies(List<Body> bodies)
            {
                referenceData = new List<(Body body, string name)>();

                for (int i = 0; i < bodies.Count; i++)
                {
                    if (bodies[i] != mainBody && (bodies[i].type == BodyType.Celestial || bodies[i].type == BodyType.Vessel))
                    {
                        referenceData.Add((bodies[i], bodies[i].name.ToUpper()));
                    }
                }
            }


            if (Input.GetKey(KeyCode.LeftAlt))
            {
                var bodies = PhysicsManager.bodies;
                FindReferenceBodies(bodies);

                if (referenceData.Count == 0)
                {
                    referenceFrameText.text = "";
                    referenceNameText.text = "";
                    PredictionManager.Instance.referenceFrameBody = null;
                    return;
                }

                if (Input.GetKeyDown(KeyCode.LeftAlt))
                {
                    textData = "...";
                    selectionTimer = selectionRefreshTime;
                }

                int delta = -(int)Input.mouseScrollDelta.y;
                index = Mathf.Clamp(index += delta, 0, referenceData.Count - 1);
                selectedBodyIndex = referenceData[index].body.bodyData.index;

                if (selectionTimer > 0)
                {
                    selectionTimer -= Time.deltaTime;
                    referenceFrameText.text = textData;
                }
                else
                {
                    textData = "";

                    for (int i = 0; i < referenceData.Count; i++)
                    {
                        if (referenceData[index].body == referenceData[i].body)
                        {
                            textData += "<b>" + referenceData[i].name + "</b>\n";
                        }
                        else
                        {
                            textData += referenceData[i].name + "\n";
                        }
                    }

                    referenceFrameText.text = textData;
                }
            }
            else
            {
                var bodies = PhysicsManager.bodies;
                FindReferenceBodies(bodies);

                if (referenceData.Count == 0)
                {
                    referenceFrameText.text = "";
                    referenceNameText.text = "";
                    PredictionManager.Instance.referenceFrameBody = null;
                    return;
                }

                int targetIndex = selectedBodyIndex >= 0 ? selectedBodyIndex : referenceData[Mathf.Clamp(index, 0, referenceData.Count - 1)].body.bodyData.index;
                int closestIndex = 0;
                int closestDistance = int.MaxValue;

                for (int i = 0; i < referenceData.Count; i++)
                {
                    int distance = Mathf.Abs(referenceData[i].body.bodyData.index - targetIndex);
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestIndex = i;
                    }
                }

                index = closestIndex;
                selectedBodyIndex = referenceData[index].body.bodyData.index;
                referenceFrameText.text = "";
                referenceNameText.text = referenceData[index].name;
                PredictionManager.Instance.referenceFrameBody = referenceData[index].body;
                textData = referenceData[index].name;
            }
        }
    }
}
