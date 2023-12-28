using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public struct SaveData
    {
        public string characterName;
        public ushort date;
        public ushort time;
        public ushort coins;
        public ushort dialogueIndex;
        public ushort[] reputations;
        public ushort sceneIndex;
        public Vector3 position;
        public Quaternion rotation;
        public Quaternion stationRotation;
    }
}
