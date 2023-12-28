using System.Collections.Generic;
using UnityEngine;

namespace Decel.Dialogue
{
    public class TestingDialogue : MonoBehaviour
    {
        [SerializeField] private TextAsset file;

        private void Start()
        {
            StartConversation();
        }

        private void StartConversation()
        {
            List<string> lines = FileManager.ReadTextAsset(file, true);

            // foreach (var line in lines)
            // {
            //     if (string.IsNullOrEmpty(line))
            //     {
            //         continue;
            //     }

            //     Debug.Log($"Segment line: {line}");
            //     DialogueLine dialogueLine = DialogueParser.Parse(line);

            //     int i = 0;
            //     foreach (DialogueData.DialogueSegment segment in dialogueLine.dialogue.segments)
            //     {
            //         Debug.Log($"Segment : [{i++}] = {segment.dialogue} [signal = {segment.startSignal}{(segment.signalDelay > 0 ? $" {segment.signalDelay}" : $"")}]");
            //     }
            // }

            DialogueManager.Instance.Say(lines);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            {
                DialogueManager.Instance.OnPromptNext();
            }
        }
    }
}
