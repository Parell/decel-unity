using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class ConfigManager : MonoBehaviour
    {
        [SerializeField] private Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Toggle vsyncToggle;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider effectSlider;
        [SerializeField] private Slider voiceSlider;
        [Space]
        [SerializeField] private Text versionText;

        private Resolution[] resolutions;
        private string saveFileName = "Config.json";

        private void Start()
        {
            FileManager.SavePath = SaveGamePath.DataPath;
            versionText.text = Application.version.ToString();
            ResetResolutionDropdown();
            fullscreenToggle.onValueChanged.AddListener(Fullscreen);
            resolutionDropdown.onValueChanged.AddListener(Resolution);
            vsyncToggle.onValueChanged.AddListener(Vsync);
            voiceSlider.onValueChanged.AddListener(VoicesVolume);
            musicSlider.onValueChanged.AddListener(MusicVolume);
            effectSlider.onValueChanged.AddListener(EffectsVolume);

            if (!FileManager.Exists(saveFileName)) { ResetSettings(); }
            Load();
        }

        private void OnApplicationQuit()
        {
            Save();
        }

        private void ResetResolutionDropdown()
        {
            resolutions = Screen.resolutions;
            var options = new List<Dropdown.OptionData>();
            int selected = 0;
            foreach (var res in resolutions)
            {
                string text = res.width + "x" + res.height/* + " @" + res.refreshRate*/;
                options.Add(new Dropdown.OptionData(text));
            }
            resolutionDropdown.options = options;
            resolutionDropdown.value = selected;
        }

        public void Resolution(int value)
        {
            Screen.SetResolution(resolutions[value].width, resolutions[value].height, Screen.fullScreen);
        }

        public void FrameRate(int value)
        {
            Application.targetFrameRate = value;
        }

        public void Fullscreen(bool value)
        {
            Screen.fullScreen = value;
        }

        public void Vsync(bool value)
        {
            if (!value) { QualitySettings.vSyncCount = 0; }
            else { QualitySettings.vSyncCount = 1; }
        }

        public void VoicesVolume(float volume)
        {
            //audioMixer.SetFloat("VoiceVolume", Mathf.Log10(volume) * 20);
        }

        public void MusicVolume(float volume)
        {
            //audioMixer.SetFloat("MusicVolume", Mathf.Log10(volume) * 20);
        }

        public void EffectsVolume(float volume)
        {
            //audioMixer.SetFloat("EffectsVolume", Mathf.Log10(volume) * 20);
        }

        public void ResetSettings()
        {
            int resolutionIndex = 0;
            for (int i = 0; i < resolutions.Length; i++)
            {
                if (Screen.currentResolution.ToString() == resolutions[i].ToString())
                {
                    resolutionIndex = i; break;
                }
            }

            ConfigData configData;
            configData.resolution = resolutionIndex;
            configData.framerate = 60;
            configData.fullscreen = true;
            configData.vsync = true;
            configData.musicVolume = 1;
            configData.effectVolume = 1;
            configData.voiceVolume = 1;
            FileManager.Save(saveFileName, configData);
        }

        private void Load()
        {
            ConfigData configData = FileManager.Load<ConfigData>(saveFileName);

            resolutionDropdown.value = configData.resolution;
            Resolution(configData.resolution);

            FrameRate(configData.framerate);

            fullscreenToggle.isOn = configData.fullscreen;
            Fullscreen(configData.fullscreen);

            vsyncToggle.isOn = configData.vsync;
            Vsync(configData.vsync);

            musicSlider.value = configData.musicVolume;
            MusicVolume(configData.musicVolume);

            effectSlider.value = configData.effectVolume;
            EffectsVolume(configData.effectVolume);

            voiceSlider.value = configData.voiceVolume;
            VoicesVolume(configData.voiceVolume);
        }

        public void Save()
        {
            ConfigData configData;
            configData.resolution = resolutionDropdown.value;
            configData.framerate = 60;
            configData.fullscreen = fullscreenToggle.isOn;
            configData.vsync = vsyncToggle.isOn;
            configData.musicVolume = musicSlider.value;
            configData.effectVolume = effectSlider.value;
            configData.voiceVolume = voiceSlider.value;
            FileManager.Save(saveFileName, configData);
        }

        private struct ConfigData
        {
            public int resolution;
            public int framerate;
            public bool fullscreen;
            public bool vsync;
            public float musicVolume;
            public float effectVolume;
            public float voiceVolume;
        }
    }
}