using UnityEngine;

namespace Decel
{
    public class VesselInformation : MonoBehaviour
    {
        public string displayName;
        public DialogueLine[] dialogue = new DialogueLine[0];
    }

    [System.Serializable]
    public class DialogueLine
    {
        [TextArea] public string text;
    }
}
