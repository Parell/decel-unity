namespace Decel.Dialogue
{
    public class DialogueLine
    {
        public SpeakerData speakerData;
        public DialogueData dialogueData;
        public CommandData commandsData;

        public bool hasSpeaker => speakerData != null;
        public bool hasDialogue => dialogueData != null;
        public bool hasCommands => commandsData != null;

        public DialogueLine(string speaker, string dialogue, string commands)
        {
            speakerData = string.IsNullOrWhiteSpace(speaker) ? null : new SpeakerData(speaker);
            dialogueData = string.IsNullOrWhiteSpace(dialogue) ? null : new DialogueData(dialogue);
            commandsData = string.IsNullOrWhiteSpace(commands) ? null : new CommandData(commands);
        }
    }
}