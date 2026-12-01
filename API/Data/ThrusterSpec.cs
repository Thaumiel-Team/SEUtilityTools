// -----------------------------------------------------------------------
// <copyright file="ThrusterSpec.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Text.RegularExpressions;

namespace SEUtilityTools.API.Data
{
    public partial class ThrusterSpec
    {
        public string SubtypeId { get; set; } = string.Empty;
        public string DisplayNameKey { get; set; } = string.Empty;
        public string CubeSize { get; set; } = string.Empty;
        public string ThrusterType { get; set; } = string.Empty;

        /// <summary>
        /// Rated force in newtons at 100% effectiveness.
        /// </summary>
        public double ForceMagnitude { get; set; }

        public double MaxPowerConsumption { get; set; }
        public double MinPowerConsumption { get; set; }
        public double? MinPlanetaryInfluence { get; set; }
        public double? MaxPlanetaryInfluence { get; set; }
        public double? EffectivenessAtMinInfluence { get; set; }
        public double? EffectivenessAtMaxInfluence { get; set; }
        public bool NeedsAtmosphereForInfluence { get; set; }
        public string SourceFile { get; set; } = string.Empty;

        public string VariantLabel
        {
            get
            {
                HashSet<string> generic = new(StringComparer.OrdinalIgnoreCase)
                {
                    "Block",
                    "Blocks",
                    "Thrust",
                    "Thruster",
                    "Thrusters"
                };

                if (!string.IsNullOrWhiteSpace(CubeSize))
                    generic.Add(CubeSize.Trim());
                    
                if (!string.IsNullOrWhiteSpace(ThrusterType))
                    generic.Add(ThrusterType.Trim());

                return string.Join(" ", SplitWords(SubtypeId).Where(w => !generic.Contains(w)));
            }
        }

        public string FriendlyName
        {
            get
            {
                string size = CubeSize?.Trim() ?? string.Empty;
                string type = ThrusterType?.Trim() ?? string.Empty;
                bool sizeKnown = !string.IsNullOrWhiteSpace(size) && !size.Equals("Unknown", StringComparison.OrdinalIgnoreCase);
                bool typeKnown = !string.IsNullOrWhiteSpace(type) && !type.Equals("Unknown", StringComparison.OrdinalIgnoreCase);

                if (sizeKnown && typeKnown)
                {
                    string name = $"{size} {type} Thruster";
                    return string.IsNullOrEmpty(VariantLabel) ? name : $"{name} - {VariantLabel}";
                }

                List<string> words = [];
                string? previous = null;
                foreach (string word in SplitWords(SubtypeId))
                {
                    if (word.Equals("Block", StringComparison.OrdinalIgnoreCase) || word.Equals("Blocks", StringComparison.OrdinalIgnoreCase) || word.Equals("Thrust", StringComparison.OrdinalIgnoreCase) || word.Equals("Thruster", StringComparison.OrdinalIgnoreCase) || word.Equals("Thrusters", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (previous is not null && word.Equals(previous, StringComparison.OrdinalIgnoreCase))
                        continue;

                    words.Add(word);
                    previous = word;
                }

                string fallback = string.Join(" ", words);
                return string.IsNullOrWhiteSpace(fallback) ? SubtypeId : fallback;
            }
        }

        private static List<string> SplitWords(string value)
        {
            List<string> words = [];
            foreach (string part in value.Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (string word in WordBoundaryRegex().Split(part))
                {
                    if (!string.IsNullOrWhiteSpace(word))
                        words.Add(word);
                }
            }

            return words;
        }

        [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
        private static partial Regex WordBoundaryRegex();
    }
}