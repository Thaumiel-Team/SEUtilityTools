namespace SEUtilityTools.API.Data
{
    public class ComponentIcon
    {
        public Dictionary<string, string> NameToPath { get; set; } = [];

        public string Name { get; set; } = string.Empty;
        public string IconPath { get; set; } = string.Empty;
    }
}