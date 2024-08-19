using UnityEngine;

namespace Dialogue
{
    public class CharacterModel3D : Character
    {
        public CharacterModel3D(string name, CharacterConfigData config, GameObject prefab) : base(name, config, prefab)
        {
            Debug.Log($"Created model3d character {name}");
        }
    }
}