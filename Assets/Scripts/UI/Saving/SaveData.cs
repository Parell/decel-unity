namespace Decel
{
    [System.Serializable]
    public struct SaveData
    {
        public string characterName;
        public ushort date;
        public ushort time;
        public QuestData[] questData;
    }
}
