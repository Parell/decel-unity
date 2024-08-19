using UnityEngine;

namespace Dialogue
{
    public class CharacterLive2D : Character
    {
        public CharacterLive2D(string name, CharacterConfigData config, GameObject prefab) : base(name, config, prefab)
        {
            Debug.Log($"Created live2d character {name}");
        }
    }
}