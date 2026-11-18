using SEUtilityTools.API.Data;

namespace SEUtilityTools.API.Data
{
    public class PlacedBlock
    {
        public required BlockData Block { get; set; }
        public string Forward { get; set; } = "Forward";
        public string Up { get; set; } = "Up";
        public int GridIndex { get; set; }

        public IReadOnlyList<InventoryItemData> InventoryItems { get; set; } = [];
        
        public double InventoryVolumeM3 { get; set; }

        public bool PushesUp
            => Forward.Equals("Down", StringComparison.OrdinalIgnoreCase);
    }
}