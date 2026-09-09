using SEUtilityTools.API.Enum;

namespace SEUtilityTools.API.Data
{
    public class ThrusterData
    {
        public required BlockData BaseBlock { get; set; }
        public ThrusterType Type { get; set; } = ThrusterType.Hydrogen;
        public float LiftForce { get; set; } = 0f;
    }
}