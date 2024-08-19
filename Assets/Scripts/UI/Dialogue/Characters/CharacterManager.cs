using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Dialogue
{
    public class CharacterManager : MonoBehaviour
    {
        public static CharacterManager Instance { get; private set; }
        private Dictionary<string, Character> characters = new Dictionary<string, Character>();

        private CharacterConfigSO config => DialogueManager.Instance.dialogueConfig.characterConfig;

        private const string CharacterCastingID = " as ";
        private const string CharacterNameID = "<charname>";
        private string characterRootPath => $"Characters/{CharacterNameID}";
        private string characterPrefabPath => $"{characterRootPath}/Character - [{CharacterNameID}]";

        [SerializeField] private RectTransform _characterScreen = null;
        public RectTransform characterScreen => _characterScreen; // Why?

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
            string[] nameData = characterName.Split(new string[] { CharacterCastingID }, System.StringSplitOptions.RemoveEmptyEntries);

            CharacterInfo result = new CharacterInfo();
            result.name = nameData[0];
            result.castingName = nameData.Length > 1 ? nameData[1] : result.name;
            result.config = config.GetConfig(result.castingName);
            result.prefab = GetPrefabForCharacter(result.castingName);

            return result;
        }

        private GameObject GetPrefabForCharacter(string characterName)
        {
            string prefabPath = FormatCharacterPath(characterPrefabPath, characterName);

            return Resources.Load<GameObject>(prefabPath);
        }

        private string FormatCharacterPath(string path, string characterName) => path.Replace(CharacterNameID, characterName);

        private Character CreateCharacterFromInfo(CharacterInfo info)
        {
            CharacterConfigData config = info.config;

            switch (config.characterType)
            {
                case Character.CharacterType.Text:
                    return new CharacterText(info.name, config);
                case Character.CharacterType.Sprite:
                case Character.CharacterType.SpriteSheet:
                    return new CharacterSprite(info.name, config, info.prefab);
                case Character.CharacterType.Live2D:
                    return new CharacterLive2D(info.name, config, info.prefab);
                case Character.CharacterType.Model3D:
                    return new CharacterModel3D(info.name, config, info.prefab);
                default:
                    return null;
            }
        }

        private class CharacterInfo
        {
            public string name = "";
            public string castingName = "";
            public CharacterConfigData config = null;
            public GameObject prefab = null;
        }
    }
}