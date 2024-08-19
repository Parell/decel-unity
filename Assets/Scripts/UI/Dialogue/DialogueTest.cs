using System.Collections;
using System.Collections.Generic;
using Decel;
using UnityEngine;

namespace Dialogue
{
    public class DialogueTest : MonoBehaviour
    {
        [SerializeField] private TextAsset file;

        private void Start()
        {
            StartCoroutine(StartConversation());
        }

        private IEnumerator StartConversation()
        {
            List<string> lines = FileManager.ReadTextAsset(file);

            Character jill = CharacterManager.Instance.CreateCharacter("Guard1 as Generic");
            Character jill1 = CharacterManager.Instance.CreateCharacter("Guard2 as Generic");
            //Character raelin = CharacterManager.Instance.CreateCharacter("Raelin");
            //Character generic = CharacterManager.Instance.CreateCharacter("Generic");

            //yield return jill.Hide();

            jill.Show();
            jill1.Show();

            yield return jill.Say(lines);
            yield return jill1.Say(lines);
            // yield return raelin.Say(lines);
            // yield return generic.Say(lines);
            //yield return null;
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

// Character admin = CharacterManager.Instance.CreateCharacter("Admin");
// admin.SetNameColor(Color.green);
// yield return admin.Say(lines);

// for (int i = 0; i < lines.Count; i++)
// {
//     string line = lines[i];

//     if (string.IsNullOrWhiteSpace(line)) { continue; }

//     DialogueLine dl = DialogueParser.Parse(line);

//     Debug.Log($"{dl.speaker.name} as [{(dl.speaker.castName != string.Empty ? dl.speaker.castName : dl.speaker.name)}] at {dl.speaker.castPosition}");

//     List<(int l, string ex)> expr = dl.speaker.castExpressions;
//     for (int j = 0; j < expr.Count; j++)
//     {
//         Debug.Log($"[Layer[{expr[j].l}] = '{expr[j].ex}']");
//     }
// }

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

// foreach (var line in lines)
// {
//     if (string.IsNullOrWhiteSpace(line))
//     {
//         continue;
//     }

//     DialogueLine dl = DialogueParser.Parse(line);

//     Debug.Log(dl.commandsData);

//     for (int i = 0; i < dl.commandsData.commands.Count; i++)
//     {
//         CommandData.Command command = dl.commandsData.commands[i];
//         Debug.Log($"Command [{i}] = '{command.name}' has arguments [{string.Join(", ", command.arguments)}]");
//     }
// }

// private IEnumerator Runn()
// {
//     yield return CommandManager.Instance.Execute("print");
//     yield return CommandManager.Instance.Execute("print_1p", "cool message");
//     yield return CommandManager.Instance.Execute("print_2p", "line 1", "line 2", "line 3");

//     yield return CommandManager.Instance.Execute("lambda");
//     yield return CommandManager.Instance.Execute("lambda_1p", "cool message");
//     yield return CommandManager.Instance.Execute("lambda_2p", "line 1", "line 2", "line 3");

//     yield return CommandManager.Instance.Execute("process");
//     yield return CommandManager.Instance.Execute("process_1p", "cool message");
//     yield return CommandManager.Instance.Execute("process_mp", "line 1", "line 2", "line 3");
// }
