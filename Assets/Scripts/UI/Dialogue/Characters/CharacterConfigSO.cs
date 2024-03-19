using UnityEngine;

namespace Dialogue
{
    [CreateAssetMenu(fileName = "CharacterConfig", menuName = "Dialogue/CharacterConfig")]
    public class CharacterConfigSO : ScriptableObject
    {
        public CharacterConfigData[] characters;
    }
}