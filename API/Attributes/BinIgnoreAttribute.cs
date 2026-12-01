// -----------------------------------------------------------------------
// <copyright file="BinIgnoreAttribute.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Attributes;

/// <summary>
/// Skips the property or field during serialization.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class BinIgnoreAttribute : Attribute;