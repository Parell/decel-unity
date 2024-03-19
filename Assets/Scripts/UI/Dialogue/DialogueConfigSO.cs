using UnityEngine;

namespace Dialogue
{
    [CreateAssetMenu(fileName = "DialogueConfig", menuName = "Dialogue/DialogueConfig")]
    public class DialogueConfigSO : ScriptableObject
    {
        public CharacterConfigSO characterConfig;
    }
}