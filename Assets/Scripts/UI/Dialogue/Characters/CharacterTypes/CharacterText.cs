using UnityEngine;

namespace Dialogue
{
    public class CharacterText : Character
    {
        public CharacterText(string name) : base(name)
        {
            Debug.Log($"Created {name}");
        }
    }
}