using UnityEngine;

namespace Dialogue
{
    public class CharacterModel3D : Character
    {
        public CharacterModel3D(string name, CharacterConfigData config) : base(name, config)
        {
            Debug.Log($"Created model3d character {name}");
        }
    }
}