using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class SelectionEditor : MonoBehaviour
    {
        [SerializeField] private InputField nameInputField;
        [Space]
        [SerializeField] private Text vesselText;
        [SerializeField] private Button leftVesselButton;
        [SerializeField] private Button rightVesselButton;
        [Space]
        [SerializeField] private Text colorText;
        [SerializeField] private Button leftColorButton;
        [SerializeField] private Button rightColorButton;
        [Space]
        [SerializeField] private Text skinText;
        [SerializeField] private Button leftSkinButton;
        [SerializeField] private Button rightSkinButton;

        public SelectionButton selectedButton;

        private void Start()
        {
            nameInputField.onValueChanged.AddListener(NameChange);
            leftVesselButton.onClick.AddListener(LeftShipButton);
            rightVesselButton.onClick.AddListener(RightShipButton);
            leftColorButton.onClick.AddListener(LeftColorButton);
            rightColorButton.onClick.AddListener(RightColorButton);
            leftSkinButton.onClick.AddListener(LeftSkinButton);
            rightSkinButton.onClick.AddListener(RightSkinButton);
        }

        public void UpdateEditor()
        {
            var selectionData = SelectionManager.Instance.selectionData;
            var selectedData = selectedButton.selectedData;

            nameInputField.text = selectedData.name.ToString();
            vesselText.text = selectionData[selectedData.vessel].name.ToUpper();
            colorText.text = selectionData[selectedData.vessel].colors[selectedData.color].colorName.ToUpper();
            skinText.text = selectionData[selectedData.vessel].skins[selectedData.skin].skinName.ToUpper();

            //Update preview
            SelectionPreview.Instance.UpdatePreview(selectedData);
        }

        #region UI
        private void NameChange(string value)
        {
            nameInputField.text = nameInputField.text.ToUpper();
            selectedButton.selectedData.name = value.ToUpper();
            selectedButton.UpdateLabel(selectedButton.selectedData.name);
        }

        private void LeftShipButton()
        {
            if (selectedButton.selectedData.vessel <= 0)
            {
                selectedButton.selectedData.vessel = SelectionManager.Instance.selectionData.Length - 1;
            }
            else
            {
                selectedButton.selectedData.vessel--;
            }

            selectedButton.selectedData.color = 0;
            selectedButton.selectedData.skin = 0;
            UpdateEditor();
        }

        private void RightShipButton()
        {
            if (selectedButton.selectedData.vessel >= SelectionManager.Instance.selectionData.Length - 1)
            {
                selectedButton.selectedData.vessel = 0;
            }
            else
            {
                selectedButton.selectedData.vessel++;
            }

            selectedButton.selectedData.color = 0;
            selectedButton.selectedData.skin = 0;
            UpdateEditor();
        }

        private void LeftColorButton()
        {
            if (selectedButton.selectedData.color <= 0)
            {
                selectedButton.selectedData.color = SelectionManager.Instance.selectionData[selectedButton.selectedData.vessel].colors.Length - 1;
            }
            else
            {
                selectedButton.selectedData.color--;
            }
            UpdateEditor();
        }

        private void RightColorButton()
        {
            if (selectedButton.selectedData.color >= SelectionManager.Instance.selectionData[selectedButton.selectedData.vessel].colors.Length - 1)
            {
                selectedButton.selectedData.color = 0;
            }
            else
            {
                selectedButton.selectedData.color++;
            }
            UpdateEditor();
        }

        private void LeftSkinButton()
        {
            if (selectedButton.selectedData.skin <= 0)
            {
                selectedButton.selectedData.skin = SelectionManager.Instance.selectionData[selectedButton.selectedData.vessel].skins.Length - 1;
            }
            else
            {
                selectedButton.selectedData.skin--;
            }
            UpdateEditor();
        }

        private void RightSkinButton()
        {
            if (selectedButton.selectedData.skin >= SelectionManager.Instance.selectionData[selectedButton.selectedData.vessel].skins.Length - 1)
            {
                selectedButton.selectedData.skin = 0;
            }
            else
            {
                selectedButton.selectedData.skin++;
            }
            UpdateEditor();
        }
        #endregion
    }
}