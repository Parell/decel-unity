using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Decel.Dialogue
{
    public class ConversationManager
    {
        private DialogueManager dialogueManager => DialogueManager.Instance;
        private Coroutine process = null;
        public bool isRunning => process != null;
        private TextArchitect textArchitect;
        private bool promptNext;

        public ConversationManager(TextArchitect textArchitect)
        {
            this.textArchitect = textArchitect;
            dialogueManager.onPromptNext += OnPromptNext;
        }

        private void OnPromptNext()
        {
            promptNext = true;
        }

        public void StartConversation(List<string> conversation)
        {
            StopConversation();

            process = dialogueManager.StartCoroutine(RunningConversation(conversation));
        }

        public void StopConversation()
        {
            if (!isRunning)
            {
                return;
            }

            dialogueManager.StopCoroutine(process);
            process = null;
        }

        private IEnumerator RunningConversation(List<string> conversation)
        {
            for (int i = 0; i < conversation.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(conversation[i]))
                {
                    continue;
                }

                DialogueLine line = DialogueParser.Parse(conversation[i]);

                if (line.hasDialogue)
                {
                    yield return RunDialogueLine(line);
                }

                if (line.hasCommands)
                {
                    yield return RunCommandsLine(line);
                }

                if (line.hasDialogue)
                {
                    yield return WaitForInput();
                }
            }
        }

        private IEnumerator RunDialogueLine(DialogueLine line)
        {
            if (line.hasSpeaker)
            {
                dialogueManager.ShowSpeakerName(line.speakerData.displayName);
            }
            else
            {
                dialogueManager.HideSpeakerName();
            }

            yield return BuildLineSegments(line.dialogueData);
        }

        private IEnumerator RunCommandsLine(DialogueLine line)
        {
            List<CommandData.Command> commands = line.commandsData.commands;

            foreach (var command in commands)
            {
                if (command.waitForCompletion)
                {
                    yield return CommandManager.Instance.Execute(command.name, command.arguments);
                }
                else
                {
                    CommandManager.Instance.Execute(command.name, command.arguments);
                }
            }

            yield return null;
        }

        private IEnumerator BuildDialogue(string line, bool append = false)
        {
            if (!append)
                textArchitect.Build(line);
            else
                textArchitect.Append(line);

            // Wait for completion
            while (textArchitect.isBuilding)
            {
                if (promptNext)
                {
                    if (!textArchitect.hurryUp)
                    {
                        textArchitect.hurryUp = true;
                    }
                    else
                    {
                        textArchitect.ForceComplete();
                    }

                    promptNext = false;
                }
                yield return null;
            }
        }

        private IEnumerator BuildLineSegments(DialogueData line)
        {
            for (int i = 0; i < line.segments.Count; i++)
            {
                DialogueData.DialogueSegment segment = line.segments[i];

                yield return WaitForDialogueSegmentSignalTrigger(segment);
                yield return BuildDialogue(segment.dialogue, segment.append);
            }

            yield return null;
        }

        private IEnumerator WaitForDialogueSegmentSignalTrigger(DialogueData.DialogueSegment segment)
        {
            switch (segment.startSignal)
            {
                case DialogueData.DialogueSegment.StartSignal.C:
                case DialogueData.DialogueSegment.StartSignal.A:
                    yield return WaitForInput();
                    break;
                case DialogueData.DialogueSegment.StartSignal.WC:
                case DialogueData.DialogueSegment.StartSignal.WA:
                    yield return new WaitForSeconds(segment.signalDelay);
                    break;
                default:
                    break;
            }
        }

        private IEnumerator WaitForInput()
        {
            while (!promptNext)
            {
                yield return null;
            }

            promptNext = false;
        }
    }
}