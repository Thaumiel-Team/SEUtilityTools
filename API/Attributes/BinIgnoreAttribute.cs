namespace SEUtilityTools.API.Attributes;

/// <summary>
/// Skips the property or field during serialization.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class BinIgnoreAttribute : Attribute
{
}