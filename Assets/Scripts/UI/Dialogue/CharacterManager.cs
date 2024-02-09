using System.Collections.Generic;
using UnityEngine;

namespace Decel.Dialogue
{
    public class CharacterManager : MonoBehaviour
    {
        public static CharacterManager Instance { get; private set; }
        private Dictionary<string, Character> characters = new Dictionary<string, Character>();

        private void Awake()
        {
            Instance = this;
        }
    }
}