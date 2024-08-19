using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dialogue
{
    public abstract class Character
    {
        public string name = "";
        public string displayName = "";
        public RectTransform root = null;
        public Animator animator;
        public CharacterConfigData config;

        protected CharacterManager characterManager = CharacterManager.Instance;
        public DialogueManager dialogueManager => DialogueManager.Instance;

        protected Coroutine coroutineRevealing, coroutineHiding; // Switch to showing
        public bool isRevealing => coroutineRevealing != null;
        public bool isHiding => coroutineHiding != null;
        public virtual bool isVisible => false;

        public Character(string name, CharacterConfigData config, GameObject prefab)
        {
            this.name = name;
            displayName = name;
            this.config = config;

            if (prefab != null)
            {
                GameObject ob = Object.Instantiate(prefab, characterManager.characterScreen);
                ob.SetActive(true);
                root = ob.GetComponent<RectTransform>();
                animator = root.GetComponentInChildren<Animator>();
            }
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

        public virtual Coroutine Show()
        {
            if (isRevealing)
            {
                return coroutineRevealing;
            }

            if (isHiding)
            {
                characterManager.StopCoroutine(coroutineHiding);
            }

            coroutineRevealing = characterManager.StartCoroutine(ShowingOrHiding(true));

            return coroutineRevealing;
        }

        public virtual Coroutine Hide()
        {
            if (isHiding)
            {
                return coroutineHiding;
            }

            if (isRevealing)
            {
                characterManager.StopCoroutine(coroutineRevealing);
            }

            coroutineHiding = characterManager.StartCoroutine(ShowingOrHiding(false));

            return coroutineHiding;
        }

        public virtual IEnumerator ShowingOrHiding(bool show) { Debug.Log("ShowingOrHiding cannot be called from Character base class."); yield return null; }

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