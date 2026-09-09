namespace SEUtilityTools.API.Data
{
    public class BlockData
    {
        public string Name {  get; set; } = string.Empty;
        public string SubtypeId { get; set; } = string.Empty;
        public string DefinitionKind { get; set; } = string.Empty;
        public string DLCType { get; set; } = string.Empty;
        public string GridSize { get; set; } = string.Empty;
        public string IconPath { get; set; } = string.Empty;
        public int PCU { get; set; }
        public int SizeX { get; set; }
        public int SizeY { get; set; }
        public int SizeZ { get; set; }
        public double InvSizeX { get; set; }
        public double InvSizeY { get; set; }
        public double InvSizeZ { get; set; }
        public Dictionary<string, int> Material { get; set; }  = [];
    }
}
