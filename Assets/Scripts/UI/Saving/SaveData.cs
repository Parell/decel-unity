namespace Decel
{
    [System.Serializable]
    public struct SaveData
    {
        public string saveName;
        public ulong playTime;
        public int casualties;
        public int spawnIndex;
        public MissionData[] missionData;
    }
}
