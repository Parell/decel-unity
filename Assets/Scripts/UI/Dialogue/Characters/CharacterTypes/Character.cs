using System.Collections.Generic;
using UnityEngine;

namespace Dialogue
{
    public abstract class Character
    {
        public string name = "";
        public string displayName = "";
        public RectTransform root = null;
        public CharacterConfigData config;

        public DialogueManager dialogueManager => DialogueManager.Instance;

        public Character(string name, CharacterConfigData config)
        {
            this.name = name;
            displayName = name;
            this.config = config;
        }

        public Coroutine Say(string dialogue) => Say(new List<string> { dialogue });

        public Coroutine Say(List<string> dialogue)
        {
            dialogueManager.ShowSpeakerName(displayName);
            UpdateTextCustomizationsOnScreen();
            return dialogueManager.Say(dialogue);
        }

        public void SetNameColor(Color color) => config.nameColor = color;
        public void SetNameFont(Font font) => config.nameFont = font;
        public void SetDialogueColor(Color color) => config.dialogueColor = color;
        public void SetDialogueFont(Font font) => config.dialogueFont = font;
        public void UpdateTextCustomizationsOnScreen() => dialogueManager.ApplySpeakerDataToDialogueContainer(config);
        public void ResetConfigurationData() => config = CharacterManager.Instance.GetCharacterConfig(name);


        public enum CharacterType
        {
            Text,
            Sprite,
            SpriteSheet,
            Live2D,
            Model3D
        }
    }
}