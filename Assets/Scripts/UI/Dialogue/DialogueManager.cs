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

            HideSpeakerName();
            dialogueContainer.dialogueText.text = "";

            textArchitect = new TextArchitect(dialogueContainer.dialogueText);
            conversationManager = new ConversationManager(textArchitect);
        }

        public void OnPromptNext()
        {
            onPromptNext?.Invoke();
        }

        public void ApplySpeakerDataToDialogueContainer(string speakerName)
        {
            Character character = CharacterManager.Instance.GetCharacter(speakerName);
            CharacterConfigData config = character != null ? character.config : CharacterManager.Instance.GetCharacterConfig(speakerName);

            ApplySpeakerDataToDialogueContainer(config);
        }

        public void ApplySpeakerDataToDialogueContainer(CharacterConfigData config)
        {
            dialogueContainer.SetDialogueColor(config.dialogueColor);
            dialogueContainer.SetDialogueFont(config.dialogueFont);
            dialogueContainer.nameContainer.SetDialogueColor(config.nameColor);
            dialogueContainer.nameContainer.SetDialogueFont(config.nameFont);
        }

        public void ShowSpeakerName(string speakerName = "")
        {
            dialogueContainer.nameContainer.Show(speakerName);
        }

        public void HideSpeakerName() => dialogueContainer.nameContainer.Hide(); // Delete?

        public Coroutine Say(string speaker, string dialogue)
        {
            List<string> conversation = new List<string>() { $"{speaker}  \"{dialogue}\"" };
            return Say(conversation);
        }

        public Coroutine Say(List<string> conversation)
        {
            return conversationManager.StartConversation(conversation);
        }
    }
}
