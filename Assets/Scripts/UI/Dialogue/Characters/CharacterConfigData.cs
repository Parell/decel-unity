using UnityEngine;

namespace Dialogue
{
    [System.Serializable]
    public class CharacterConfigData
    {
        public string name;
        public string alias;
        public Character.CharacterType characterType;
        [Space]
        public Color nameColor;
        public Color dialogueColor;
        public Font nameFont;
        public Font dialogueFont;

        public CharacterConfigData Copy()
        {
            CharacterConfigData result = new CharacterConfigData
            {
                name = name,
                alias = alias,
                characterType = characterType,
                nameFont = nameFont,
                dialogueFont = dialogueFont,
                nameColor = new Color(nameColor.r, nameColor.g, nameColor.b, nameColor.a),
                dialogueColor = new Color(dialogueColor.r, dialogueColor.g, dialogueColor.b, dialogueColor.a)
            };

            return result;
        }

        private static Color defaultColor => DialogueManager.Instance.dialogueConfig.defaultColor;
        private static Font defaultFont => DialogueManager.Instance.dialogueConfig.defaultFont;

        public static CharacterConfigData Default
        {
            get
            {
                CharacterConfigData result = new CharacterConfigData
                {
                    name = "",
                    alias = "",
                    characterType = Character.CharacterType.Text,
                    nameFont = defaultFont,
                    dialogueFont = defaultFont,
                    nameColor = new Color(defaultColor.r, defaultColor.g, defaultColor.b, defaultColor.a),
                    dialogueColor = new Color(defaultColor.r, defaultColor.g, defaultColor.b, defaultColor.a)
                };

                return result;
            }
        }
    }
}