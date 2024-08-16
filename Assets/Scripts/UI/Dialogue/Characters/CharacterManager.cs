using System.Collections.Generic;
using UnityEngine;

namespace Dialogue
{
    public class CharacterManager : MonoBehaviour
    {
        public static CharacterManager Instance { get; private set; }
        private Dictionary<string, Character> characters = new Dictionary<string, Character>();

        private CharacterConfigSO config => DialogueManager.Instance.dialogueConfig.characterConfig;

        private void Awake()
        {
            Instance = this;
        }

        public CharacterConfigData GetCharacterConfig(string characterName)
        {
            return config.GetConfig(characterName);
        }

        public Character CreateCharacter(string characterName)
        {
            if (characters.ContainsKey(characterName.ToLower()))
            {
                Debug.LogWarning($"A character called {characterName} already exists. Did not create the character.");
                return null;
            }

            CharacterInfo info = GetCharacterInfo(characterName);
            Character character = CreateCharacterFromInfo(info);
            characters.Add(characterName.ToLower(), character);
            return character;
        }

        public Character GetCharacter(string characterName, bool createIfDoesNotExist = false)
        {
            if (characters.ContainsKey(characterName.ToLower()))
            {
                return characters[characterName.ToLower()];
            }
            else if (createIfDoesNotExist)
            {
                return CreateCharacter(characterName);
            }

            return null;
        }

        private CharacterInfo GetCharacterInfo(string characterName)
        {
            CharacterInfo result = new CharacterInfo
            {
                name = characterName,
                config = config.GetConfig(characterName)
            };

            return result;
        }

        private Character CreateCharacterFromInfo(CharacterInfo info)
        {
            CharacterConfigData config = info.config;

            switch (config.characterType)
            {
                case Character.CharacterType.Text:
                    return new CharacterText(info.name, config);
                case Character.CharacterType.Sprite:
                case Character.CharacterType.SpriteSheet:
                    return new CharacterSprite(info.name, config);
                case Character.CharacterType.Live2D:
                    return new CharacterLive2D(info.name, config);
                case Character.CharacterType.Model3D:
                    return new CharacterModel3D(info.name, config);
                default:
                    return null;
            }
        }

        private class CharacterInfo
        {
            public string name = "";
            public CharacterConfigData config = null;
        }
    }
}