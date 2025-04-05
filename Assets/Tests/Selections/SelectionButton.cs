using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    [DefaultExecutionOrder(-100)]
    public class SelectionButton : MonoBehaviour
    {
        private Text labelText;
        private Button button;
        public SelectionManager.SelectedData selectedData;

        private void Start()
        {
            labelText = GetComponentInChildren<Text>();
            button = GetComponent<Button>();
            button.onClick.AddListener(SwitchSelectionEditor);
        }

        public void UpdateLabel(string text)
        {
            labelText.text = text;
        }

        public void SwitchSelectionEditor()
        {
            var selectionEditor = SelectionManager.Instance.selectionEditor;

            if (selectionEditor.selectedButton == this)
            {
                selectionEditor.UpdateEditor();
                SelectionManager.Instance.EnableSelectionEditor(false);
            }
            else
            {
                SelectionManager.Instance.EnableSelectionEditor(true);
                selectionEditor.selectedButton = this;
                selectionEditor.UpdateEditor();
            }
        }
    }
}