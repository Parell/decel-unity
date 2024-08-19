using UnityEngine;

namespace Dialogue
{
    public class CharacterText : Character
    {
        public CharacterText(string name, CharacterConfigData config) : base(name, config, prefab: null)
        {
            Debug.Log($"Created text character {name}");
        }
    }
}