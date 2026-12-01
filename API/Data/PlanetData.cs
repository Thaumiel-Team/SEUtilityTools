// -----------------------------------------------------------------------
// <copyright file="PlanetData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Data
{
    public class PlanetData
    {
        public string SubtypeId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>
        /// Surface gravity in g (1.0 = 9.81 m/s^2).
        /// </summary>
        public double SurfaceGravity { get; set; } = 1.0;

        /// <summary>
        /// Null when the file does not specify a falloff power.
        /// </summary>
        public double? GravityFalloffPower { get; set; }

        public bool HasAtmosphere { get; set; }

        /// <summary>
        /// Null when the &lt;Density&gt; tag is absent.
        /// </summary>
        public double? AtmosphereDensity { get; set; }

        public double OxygenDensity { get; set; }
        public bool Breathable { get; set; }

        /// <summary>
        /// Null when the &lt;LimitAltitude&gt; tag is absent.
        /// </summary>
        public double? AtmosphereLimitAltitude { get; set; }

        public double MaxWindSpeed { get; set; }
        public double HillMin { get; set; }
        public double HillMax { get; set; }

        /// <summary>
        /// Typical diameter in meters from the default Star System world's save
        /// (<c>Content/CustomWorlds/Star System/SANDBOX_0_0_0_.sbs</c> planet
        /// <c>Radius</c> × 2), falling back to voxel file names
        /// (<c>*.vx2</c>, e.g. <c>EarthLike-...d120000.vx2</c>).
        /// Null when neither source had this planet.
        /// </summary>
        public double? SuggestedDiameterMeters { get; set; }

        /// <summary>
        /// Gravity falloff from the Star System world's save
        /// </summary>
        public double? WorldGravityFalloff { get; set; }

        public string SourceFile { get; set; } = string.Empty;
    }
}