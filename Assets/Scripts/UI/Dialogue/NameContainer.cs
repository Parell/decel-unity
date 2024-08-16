using UnityEngine;
using UnityEngine.UI;

namespace Dialogue
{
    [System.Serializable]
    public class NameContainer
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text nameText;

        public void SetDialogueColor(Color color) => nameText.color = color;
        public void SetDialogueFont(Font font) => nameText.font = font;

        public void Show(string nameToShow)
        {
            root.SetActive(true);
            if (nameToShow != string.Empty)
            {
                nameText.text = nameToShow;
            }
        }

        public void Hide()
        {
            root.SetActive(false);
        }
    }
}
