// -----------------------------------------------------------------------
// <copyright file="BinPropertyAttribute.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Attributes;

/// <summary>
/// Controls the serialized name, order and requiredness of a property or field.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class BinPropertyAttribute : Attribute
{
    public string? Name { get; set; }
    public int Order { get; set; }
    public bool Required { get; set; }
}