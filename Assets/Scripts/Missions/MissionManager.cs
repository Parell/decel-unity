using System.Collections;
using UnityEngine;

namespace Decel
{
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }
        public static bool IsPlaying
        {
            get { return Instance != null && Instance.playing; }
        }

        [SerializeField] private float wordDelay = 0.04f;
        [SerializeField] private float lineDelay = 0.45f;
        [SerializeField] private float vesselDelay = 0.9f;
        [SerializeField] private float orbitRadius = 18f;
        [SerializeField] private float orbitHeight = 4f;
        [SerializeField] private float orbitSpeed = 18f;

        private Mission[] missions;
        private LocalCamera localCamera;
        private HudManager hudManager;
        private VesselInformation[] vessels = new VesselInformation[0];
        private bool playing;
        private bool skipRequested;
        private int savedTimeScaleIndex;
        private float savedTimeScale;
        private bool savedPauseVisible;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            hudManager = HudManager.Instance;
            if (hudManager == null)
            {
                HudManager[] managers = FindObjectsOfType<HudManager>(true);
                if (managers.Length > 0)
                {
                    hudManager = managers[0];
                }
            }
        }

        private void Start()
        {
            missions = FindObjectsOfType<Mission>();
            CheckIDs();
            LoadMissions();

            for (int i = 0; i < missions.Length; i++)
            {
                if (missions[i].missionState == MissionState.InProgress)
                {
                    missions[i].InstantiateMissionStep();
                }

                EventsManager.Instance.MissionStateChange(missions[i]);
            }
        }

        private void OnEnable()
        {
            EventsManager.Instance.onStartMission += StartMission;
            EventsManager.Instance.onAdvanceMission += AdvanceMission;
            EventsManager.Instance.onMissionStateChange += MissionStateChange;
        }

        private void OnDisable()
        {
            EventsManager.Instance.onStartMission -= StartMission;
            EventsManager.Instance.onAdvanceMission -= AdvanceMission;
            EventsManager.Instance.onMissionStateChange -= MissionStateChange;
        }

        private void Update()
        {
            if (playing && Input.GetKeyDown(KeyCode.Space))
            {
                SkipDialogue();
            }

            for (int i = 0; i < missions.Length; i++)
            {
                if (missions[i].missionState == MissionState.CantStart && missions[i].PrerequisitesFinished()
                && (PhysicsManager.mainBody.rb.position - missions[i].transform.position).sqrMagnitude < (missions[i].missionStartDistance * missions[i].missionStartDistance))
                {
                    UpdateMissionState(missions[i], MissionState.InProgress);
                    missions[i].InstantiateMissionStep();
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                RestoreDialogue();
                Instance = null;
            }
        }

        private void UpdateMissionState(Mission mission, MissionState missionState)
        {
            mission.missionState = missionState;
            EventsManager.Instance.MissionStateChange(mission);
        }

        private void MissionStateChange(Mission quest)
        {
            // only update the quest state if this point has the corresponding quest
            // if (quest.info.id.Equals(questId))
            // {
            //     currentQuestState = quest.state;
            //     questIcon.SetState(currentQuestState, startPoint, finishPoint);
            // }
        }

        private void StartMission(Mission mission)
        {
            mission.InstantiateMissionStep();
            UpdateMissionState(mission, MissionState.InProgress);
        }

        private void AdvanceMission(Mission mission)
        {
            // move on to the next step
            mission.stepIndex++;

            if (mission.StepExists())
            {
                // if there are more steps, instantiate the next one
                mission.InstantiateMissionStep();
            }
            else
            {
                // if there are no more steps, then we've finished all of them for this quest
                UpdateMissionState(mission, MissionState.Finished);
            }
        }

        public bool BeginDialogue(VesselInformation[] introVessels)
        {
            if (playing)
            {
                return false;
            }

            int count = 0;
            if (introVessels != null)
            {
                for (int i = 0; i < introVessels.Length; i++)
                {
                    if (introVessels[i] != null && introVessels[i].gameObject.activeInHierarchy)
                    {
                        count++;
                    }
                }
            }

            if (count == 0)
            {
                return false;
            }

            if (hudManager == null)
            {
                hudManager = HudManager.Instance;
                if (hudManager == null)
                {
                    HudManager[] managers = FindObjectsOfType<HudManager>(true);
                    if (managers.Length > 0)
                    {
                        hudManager = managers[0];
                    }
                }
            }

            if (hudManager == null || !hudManager.HasDialogueUI)
            {
                Debug.LogError("Mission dialogue UI is not configured on HudManager.");
                return false;
            }

            vessels = new VesselInformation[count];
            int index = 0;
            for (int i = 0; i < introVessels.Length; i++)
            {
                if (introVessels[i] != null && introVessels[i].gameObject.activeInHierarchy)
                {
                    vessels[index++] = introVessels[i];
                }
            }

            if (!localCamera)
            {
                localCamera = FindObjectOfType<LocalCamera>();
            }

            playing = true;
            skipRequested = false;
            savedPauseVisible = false;

            if (MenuManager.Instance != null)
            {
                savedPauseVisible = MenuManager.Instance.PauseVisible;
                if (savedPauseVisible)
                {
                    MenuManager.Instance.SetPauseVisible(false);
                }
                MenuManager.Instance.SetHudVisible(false);
            }

            if (PhysicsManager.Instance != null)
            {
                savedTimeScaleIndex = PhysicsManager.timeScaleIndex;
                savedTimeScale = PhysicsManager.timeScale;
                PhysicsManager.timeScaleIndex = 0;
                PhysicsManager.timeScale = 0f;
            }

            StartCoroutine(PlayDialogue());
            return true;
        }

        public void SkipDialogue()
        {
            if (!playing)
            {
                return;
            }

            skipRequested = true;
            if (localCamera != null)
            {
                localCamera.EndCinematic();
            }
        }

        private void CheckIDs()
        {
            for (int i = 0; i < missions.Length; i++)
            {
                for (int j = 0; j < missions.Length; j++)
                {
                    if (missions[i] == missions[j]) { continue; }

                    if (missions[i].missionID == missions[j].missionID)
                    {
                        Debug.LogError($"{missions[i].name} and {missions[j].name} have the same mission ID's");
                        break;
                    }
                }
            }
        }

        private IEnumerator PlayDialogue()
        {
            for (int i = 0; i < vessels.Length; i++)
            {
                if (skipRequested)
                {
                    break;
                }

                VesselInformation info = vessels[i];
                if (!info)
                {
                    continue;
                }

                Body body = info.GetComponent<Body>();
                float radius = orbitRadius;
                if (body != null)
                {
                    radius = Mathf.Max(radius, Mathf.Max(8f, body.bodyData.size * 3f));
                }

                if (localCamera != null)
                {
                    localCamera.BeginCinematic(info.transform, radius, orbitHeight, orbitSpeed);
                    while (!skipRequested && localCamera != null && localCamera.CinematicTransitioning)
                    {
                        yield return null;
                    }
                }

                if (skipRequested)
                {
                    break;
                }

                hudManager.DialoguePanel.SetActive(true);
                hudManager.DialogueNameText.text = "";
                hudManager.DialogueText.text = "";
                hudManager.DialogueHintText.text = "PRESS SPACE TO SKIP";
                hudManager.DialogueNameText.text = string.IsNullOrWhiteSpace(info.displayName) ? info.name : info.displayName;
                hudManager.DialogueText.text = "";

                DialogueLine[] lines = info.dialogue;
                if (lines != null && lines.Length > 0)
                {
                    for (int j = 0; j < lines.Length; j++)
                    {
                        if (skipRequested)
                        {
                            break;
                        }

                        if (lines[j] == null || string.IsNullOrWhiteSpace(lines[j].text))
                        {
                            continue;
                        }

                        string[] words = lines[j].text.Split(new char[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                        hudManager.DialogueText.text = "";
                        for (int k = 0; k < words.Length; k++)
                        {
                            if (skipRequested)
                            {
                                break;
                            }

                            if (hudManager.DialogueText.text.Length > 0)
                            {
                                hudManager.DialogueText.text += " ";
                            }

                            hudManager.DialogueText.text += words[k];

                            float wait = 0f;
                            while (wait < wordDelay)
                            {
                                if (skipRequested)
                                {
                                    break;
                                }

                                wait += Time.unscaledDeltaTime;
                                yield return null;
                            }
                        }

                        float lineWait = 0f;
                        while (lineWait < lineDelay)
                        {
                            if (skipRequested)
                            {
                                break;
                            }

                            lineWait += Time.unscaledDeltaTime;
                            yield return null;
                        }
                    }
                }

                float vesselWait = 0f;
                while (vesselWait < vesselDelay)
                {
                    if (skipRequested)
                    {
                        break;
                    }

                    vesselWait += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            if (localCamera != null)
            {
                localCamera.EndCinematic();
                while (localCamera != null && localCamera.CinematicReturning)
                {
                    yield return null;
                }
            }

            RestoreDialogue();
        }

        private void RestoreDialogue()
        {
            if (hudManager == null)
            {
                hudManager = HudManager.Instance;
                if (hudManager == null)
                {
                    HudManager[] managers = FindObjectsOfType<HudManager>(true);
                    if (managers.Length > 0)
                    {
                        hudManager = managers[0];
                    }
                }
            }

            if (!playing)
            {
                if (hudManager != null && hudManager.DialoguePanel != null)
                {
                    hudManager.DialoguePanel.SetActive(false);
                }
                return;
            }

            playing = false;
            skipRequested = false;
            StopAllCoroutines();

            if (localCamera != null)
            {
                localCamera.EndCinematic();
            }

            if (PhysicsManager.Instance != null)
            {
                PhysicsManager.timeScaleIndex = savedTimeScaleIndex;
                PhysicsManager.timeScale = savedTimeScale;
            }

            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.SetHudVisible(true);
                if (savedPauseVisible)
                {
                    MenuManager.Instance.SetPauseVisible(true);
                }
            }

            hudManager.DialogueNameText.text = "";
            hudManager.DialogueText.text = "";
            hudManager.DialogueHintText.text = "";
            hudManager.DialoguePanel.SetActive(false);
        }

        public void SaveMissions()
        {
            MissionData[] missionData = new MissionData[missions.Length];

            for (int i = 0; i < missions.Length; i++)
            {
                missionData[i] = new MissionData(missions[i].missionID, missions[i].missionState);
            }

            SavesManager.Instance.saveData.missionData = missionData;
        }

        private void LoadMissions()
        {
            MissionData[] missionData = SavesManager.Instance.saveData.missionData;

            if (missions.Length != missionData.Length)
            {
                Debug.Log("The number of missions in the scene is diffrent then mission data saved");
            }

            for (int i = 0; i < missions.Length; i++)
            {
                for (int j = 0; j < missionData.Length; j++)
                {
                    if (missions[i].missionID == missionData[j].missionID)
                    {
                        missions[i].missionState = missionData[j].missionState;
                        break;
                    }
                }
            }
        }
    }
}
