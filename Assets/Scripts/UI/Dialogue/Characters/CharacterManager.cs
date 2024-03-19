using System.Collections.Generic;
using UnityEngine;

namespace Dialogue
{
    public class CharacterManager : MonoBehaviour
    {
        public static CharacterManager Instance { get; private set; }
        private Dictionary<string, Character> characters = new Dictionary<string, Character>();

        private void Awake()
        {
            Instance = this;
        }

        public Character CreateCharacter(string characterName)
        {
            if (characters.ContainsKey(characterName.ToLower()))
            {
                Debug.LogWarning($"A Character called {characterName} already exists. Did not create character.");
                return null;
            }

            return null;
        }
    }
}