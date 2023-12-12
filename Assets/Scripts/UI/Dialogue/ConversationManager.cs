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
            }
        }

        private IEnumerator RunDialogueLine(DialogueLine line)
        {
            if (line.hasSpeaker)
            {
                dialogueManager.ShowSpeakerName(line.speaker);
            }
            else
            {
                dialogueManager.HideSpeakerName();
            }

            //yield return BuildDialogue(line.dialogue);

            yield return WaitForInput();
        }

        private IEnumerator RunCommandsLine(DialogueLine line)
        {
            Debug.Log(line.commands);
            yield return null;
        }

        private IEnumerator BuildDialogue(string line)
        {
            textArchitect.Build(line);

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