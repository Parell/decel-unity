using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class ConfigMenu : MonoBehaviour
    {
        [SerializeField] private Dropdown resolutionDropdown;
        [SerializeField] private Dropdown framerateDropdown;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Toggle vsyncToggle;
        [SerializeField] private Slider masterSlider;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider effectsSlider;
        [Space]
        //[SerializeField] private AudioMixer audioMixer;
        [SerializeField] private int[] framerates = { 30, 60, 120, 10000 };
        private Resolution[] resolutions;

        private void Start()
        {
            ResetFramerateDropdown();
            ResetResolutionDropdown();
            fullscreenToggle.onValueChanged.AddListener(Fullscreen);
            resolutionDropdown.onValueChanged.AddListener(Resolution);
            framerateDropdown.onValueChanged.AddListener(FrameRate);
            vsyncToggle.onValueChanged.AddListener(Vsync);
            masterSlider.onValueChanged.AddListener(MasterVolume);
            musicSlider.onValueChanged.AddListener(MusicVolume);
            effectsSlider.onValueChanged.AddListener(EffectsVolume);
            if (!PlayerPrefs.HasKey("quality"))
            {
                ResetSettings();
            }
            Load();
        }

        private void ResetFramerateDropdown()
        {
            var options = new List<Dropdown.OptionData>();
            int selected = 0;
            foreach (var value in framerates)
            {
                string text = value.ToString();
                if (value == framerates[framerates.Length - 1])
                {
                    text = "NO LIMIT";
                }

                options.Add(new Dropdown.OptionData(text));
            }
            framerateDropdown.options = options;
            framerateDropdown.value = selected;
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
            var resolution = resolutions[value];
            Screen.SetResolution((int)resolution.width, (int)resolution.height, Screen.fullScreen);
        }

        public void FrameRate(int value)
        {
            Application.targetFrameRate = framerates[value];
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

        public void MasterVolume(float volume)
        {
            //audioMixer.SetFloat("MasterVolume", Mathf.Log10(volume) * 20);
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
            PlayerPrefs.SetInt("quality", 2);
            PlayerPrefs.SetInt("resolution", 7);
            PlayerPrefs.SetInt("framerate", 1);
            PlayerPrefs.SetInt("fullscreen", BoolToInt(false));
            PlayerPrefs.SetFloat("sensitivity", 1);
            PlayerPrefs.SetInt("vsync", 1);
            PlayerPrefs.SetFloat("master", 1);
            PlayerPrefs.SetFloat("music", 1);
            PlayerPrefs.SetFloat("effects", 1);
        }

        private void Load()
        {
            int quality = PlayerPrefs.GetInt("quality");
            int resolution = PlayerPrefs.GetInt("resolution");
            int framerate = PlayerPrefs.GetInt("framerate");
            bool fullscreen = IntToBool(PlayerPrefs.GetInt("fullscreen", 0));
            bool vsync = IntToBool(PlayerPrefs.GetInt("vsync", 0));
            float master = PlayerPrefs.GetFloat("master");
            float music = PlayerPrefs.GetFloat("music");
            float effects = PlayerPrefs.GetFloat("effects");
            masterSlider.value = master;
            MasterVolume(master);
            musicSlider.value = music;
            MusicVolume(music);
            effectsSlider.value = effects;
            EffectsVolume(effects);
            resolutionDropdown.value = resolution;
            Resolution(resolution);
            framerateDropdown.value = framerate;
            FrameRate(framerate);
            fullscreenToggle.isOn = fullscreen;
            Fullscreen(fullscreen);
            vsyncToggle.isOn = vsync;
            Vsync(vsync);
        }

        public void Save()
        {
            PlayerPrefs.SetInt("resolution", resolutionDropdown.value);
            PlayerPrefs.SetInt("framerate", framerateDropdown.value);
            PlayerPrefs.SetInt("fullscreen", BoolToInt(fullscreenToggle.isOn));
            PlayerPrefs.SetInt("vsync", BoolToInt(vsyncToggle.isOn));
            PlayerPrefs.SetFloat("master", masterSlider.value);
            PlayerPrefs.SetFloat("music", musicSlider.value);
            PlayerPrefs.SetFloat("effects", effectsSlider.value);
        }

        private int BoolToInt(bool value)
        {
            if (value)
                return 1;
            else
                return 0;
        }

        private bool IntToBool(int value)
        {
            if (value != 0)
                return true;
            else
                return false;
        }

        private void OnApplicationQuit()
        {
            Save();
        }
    }
}