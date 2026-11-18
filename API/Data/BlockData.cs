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

        /// <summary>
        /// Idle draw in MW. Charge rate for batteries.
        /// </summary>
        public double RequiredPowerInput { get; set; }

        /// <summary>
        /// Additional draw in MW when active.
        /// </summary>
        public double OperationalPowerConsumption { get; set; }

        /// <summary>
        /// Rated output in MW.
        /// </summary>
        public double MaxPowerOutput { get; set; }

        /// <summary>
        /// Energy storage in MWh.
        /// </summary>
        public double MaxStoredPower { get; set; }

        /// <summary>
        /// Thruster idle draw in MW.
        /// </summary>
        public double ThrusterMaxPowerConsumption { get; set; }

        /// <summary>
        /// Thruster min draw in MW.
        /// </summary>
        public double ThrusterMinPowerConsumption { get; set; }
    }
}