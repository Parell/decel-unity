using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public struct SaveData
    {
        public string characterName;
        public int date;
        public int time;
        public int coins;
        public int dialogueIndex;
        public int[] reputations;
        public int sceneIndex;
        public Vector3 position;
        public Quaternion rotation;
        public Quaternion stationRotation;
    }
}
