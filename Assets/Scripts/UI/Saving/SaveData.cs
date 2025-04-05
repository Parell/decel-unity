namespace Decel
{
    [System.Serializable]
    public struct SaveData
    {
        public string saveName;
        public ulong playTime;
        public MissionData[] missionData;
        public int savedDockingPointIndex;
    }
}
