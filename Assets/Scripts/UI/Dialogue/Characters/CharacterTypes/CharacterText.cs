using UnityEngine;

namespace Dialogue
{
    public class CharacterText : Character
    {
        public CharacterText(string name, CharacterConfigData config) : base(name, config)
        {
            Debug.Log($"Created text character {name}");
        }
    }
}