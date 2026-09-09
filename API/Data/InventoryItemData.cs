namespace SEUtilityTools.API.Data
{
    public class InventoryItemData
    {
        public string Kind { get; set; } = string.Empty;
        public string SubtypeId { get; set; } = string.Empty;
        public double Amount { get; set; }

        public string Key => $"{Kind}/{SubtypeId}";
    }
}
