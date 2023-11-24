using UnityEngine;

namespace Decel
{
    public class SelectionManager : MonoBehaviour
    {
        public static SelectionManager Instance { get; private set; }

        public SelectionEditor selectionEditor;
        public SelectionData[] selectionData;
        private SelectionButton[] selectionButtons;

        private void Start()
        {
            Instance = this;

            selectionEditor.gameObject.SetActive(false);
            selectionButtons = GetComponentsInChildren<SelectionButton>();

            FileManager.SavePath = SaveGamePath.DataPath;
            if (!FileManager.Exists("Selection.json")) { ResetSelected(); }
            LoadSelected();

            for (int i = 0; i < selectionButtons.Length; i++)
            {
                selectionButtons[i].UpdateLabel(selectionButtons[i].selectedData.name);
            }
        }

        public void EnableSelectionEditor(bool state)
        {
            if (state)
            {
                SaveSelected();
                LoadSelected();
                selectionEditor.gameObject.SetActive(true);
            }
            else
            {
                SaveSelected();
                selectionEditor.selectedButton = null;
                selectionEditor.gameObject.SetActive(false);
            }
        }

        public static SelectionButton[] SelectionButtons
        {
            get { return Instance.selectionButtons; }
        }

        #region Data
        private void SaveSelected()
        {
            var selectedDataPackage = new SelectedDataPackage
            {
                selectedData = new SelectedData[selectionButtons.Length]
            };

            for (int i = 0; i < selectionButtons.Length; i++)
            {
                selectedDataPackage.selectedData[i] = selectionButtons[i].selectedData;
            }

            FileManager.Save("Selection.json", selectedDataPackage);
        }

        private void LoadSelected()
        {
            var selectedDataPackage = FileManager.Load<SelectedDataPackage>("Selection.json");

            for (int i = 0; i < selectionButtons.Length; i++)
            {
                selectionButtons[i].selectedData = selectedDataPackage.selectedData[i];
            }
        }

        private void ResetSelected()
        {
            var selectedDataPackage = new SelectedDataPackage
            {
                selectedData = new SelectedData[selectionButtons.Length]
            };

            selectedDataPackage.selectedData[0].name = "NONAME";
            selectedDataPackage.selectedData[0].vessel = 0;
            selectedDataPackage.selectedData[0].color = 0;
            selectedDataPackage.selectedData[0].skin = 0;

            selectedDataPackage.selectedData[1].name = "NONAME";
            selectedDataPackage.selectedData[1].vessel = 0;
            selectedDataPackage.selectedData[1].color = 0;
            selectedDataPackage.selectedData[1].skin = 0;

            selectedDataPackage.selectedData[2].name = "NONAME";
            selectedDataPackage.selectedData[2].vessel = 0;
            selectedDataPackage.selectedData[2].color = 0;
            selectedDataPackage.selectedData[2].skin = 0;

            FileManager.Save("Selection.json", selectedDataPackage);
        }

        private void OnApplicationQuit()
        {
            SaveSelected();
        }

        private struct SelectedDataPackage
        {
            public SelectedData[] selectedData;
        }

        [System.Serializable]
        public struct SelectedData
        {
            public string name;
            public int vessel;
            public int skin;
            public int color;
        }

        [System.Serializable]
        public struct SelectionData
        {
            public string name;
            public Skins[] skins;
            public Colors[] colors;

            [System.Serializable]
            public struct Skins
            {
                public string skinName;
                public GameObject skinVisual;
                public Material skinMaterial;
                public Texture skinTexture;
            }
            [System.Serializable]
            public struct Colors
            {
                public string colorName;
                public Color primaryColor;
            }
        }
        #endregion
    }
}
