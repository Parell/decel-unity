using UnityEngine;

namespace Dialogue
{
    public class CharacterSprite : Character
    {
        public CharacterSprite(string name, CharacterConfigData config) : base(name, config)
        {
            Debug.Log($"Created sprite character {name}");
        }
    }
}