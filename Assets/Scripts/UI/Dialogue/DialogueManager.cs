using System.Collections.Generic;
using UnityEngine;

namespace Dialogue
{
    public class DialogueManager : MonoBehaviour
    {
        public static DialogueManager Instance { get; private set; }

        [SerializeField] private DialogueConfigSO _dialogueConfig;
        public DialogueConfigSO dialogueConfig => _dialogueConfig;

        public DialogueContainer dialogueContainer = new DialogueContainer();
        private ConversationManager conversationManager;
        private TextArchitect textArchitect;

        public delegate void DialogueManagerEvent();
        public event DialogueManagerEvent onPromptNext;

        public bool isRunningConversation => conversationManager.isRunning;

        private void Awake()
        {
            Instance = this;
            Initalize();
        }

        private bool initalized;

        private void Initalize()
        {
            if (initalized) { return; }

            dialogueContainer.nameContainer.Hide();
            dialogueContainer.dialogueText.text = "";

            textArchitect = new TextArchitect(dialogueContainer.dialogueText);
            conversationManager = new ConversationManager(textArchitect);
        }

        public void OnPromptNext()
        {
            onPromptNext?.Invoke();
        }

        public void ShowSpeakerName(string speakerName = "")
        {
            if (speakerName.ToLower() != "narrator")
            {
                dialogueContainer.nameContainer.Show(speakerName);
            }
            else
            {
                HideSpeakerName();
            }
        }

        public void HideSpeakerName() => dialogueContainer.nameContainer.Hide();

        public void Say(string speaker, string dialogue)
        {
            List<string> conversation = new List<string>() { $"{speaker}  \"{dialogue}\"" };
            Say(conversation);
        }

        public void Say(List<string> conversation)
        {
            conversationManager.StartConversation(conversation);
        }
    }
}
