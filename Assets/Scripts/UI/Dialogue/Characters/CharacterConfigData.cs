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
    }
}