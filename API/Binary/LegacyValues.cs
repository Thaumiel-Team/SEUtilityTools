// -----------------------------------------------------------------------
// <copyright file="LegacyValues.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;

namespace SEUtilityTools.API.Binary;

internal static class LegacyValues
{
    public static string GetString(Dictionary<string, object?> members, string name, string fallback = "")
    {
        if (!members.TryGetValue(name, out object? value) || value is null)
            return fallback;

        return value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture) ?? fallback;
    }

    public static int GetInt32(Dictionary<string, object?> members, string name, int fallback = 0)
    {
        if (!members.TryGetValue(name, out object? value) || value is null)
            return fallback;

        return TryToInt32(value, out int result) ? result : fallback;
    }

    public static long GetInt64(Dictionary<string, object?> members, string name, long fallback = 0)
    {
        if (!members.TryGetValue(name, out object? value) || value is null)
            return fallback;

        return TryToInt64(value, out long result) ? result : fallback;
    }

    public static float GetSingle(Dictionary<string, object?> members, string name, float fallback = 0)
    {
        if (!members.TryGetValue(name, out object? value) || value is null)
            return fallback;

        return value switch
        {
            float number => number,
            double number => (float)number,
            _ => TryToDouble(value, out double result) ? (float)result : fallback,
        };
    }

    public static double GetDouble(Dictionary<string, object?> members, string name, double fallback = 0)
    {
        if (!members.TryGetValue(name, out object? value) || value is null)
            return fallback;

        if (value is double number)
            return number;

        if (value is float single)
            return single;

        return TryToDouble(value, out double result) ? result : fallback;
    }

    public static TimeSpan GetTimeSpan(Dictionary<string, object?> members, string name, TimeSpan fallback = default)
    {
        if (!members.TryGetValue(name, out object? value) || value is null)
            return fallback;

        return value switch
        {
            TimeSpan timeSpan => timeSpan,
            long ticks => TimeSpan.FromTicks(ticks),
            int ticks => TimeSpan.FromTicks(ticks),
            _ => fallback,
        };
    }

    public static Dictionary<string, string> GetStringDictionary(Dictionary<string, object?> members, string name)
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        if (!members.TryGetValue(name, out object? value) || value is not Dictionary<object, object?> entries)
            return result;

        foreach ((object key, object? entryValue) in entries)
        {
            string? keyText = key as string ?? Convert.ToString(key, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(keyText))
                continue;

            result[keyText] = entryValue as string ?? Convert.ToString(entryValue, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        return result;
    }

    public static Dictionary<string, int> GetInt32Dictionary(Dictionary<string, object?> members, string name)
    {
        Dictionary<string, int> result = new(StringComparer.Ordinal);
        if (!members.TryGetValue(name, out object? value) || value is not Dictionary<object, object?> entries)
            return result;

        foreach ((object key, object? entryValue) in entries)
        {
            string? keyText = key as string ?? Convert.ToString(key, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(keyText))
                continue;

            if (TryToInt32(entryValue, out int number))
                result[keyText] = number;
        }

        return result;
    }

    public static Dictionary<string, object?>? GetObject(Dictionary<string, object?> members, string name) =>
        members.TryGetValue(name, out object? value) ? value as Dictionary<string, object?> : null;

    public static List<T> GetList<T>(Dictionary<string, object?> members, string name, Func<Dictionary<string, object?>, T> map)
    {
        List<T> result = [];
        if (!members.TryGetValue(name, out object? value) || value is not List<object?> items)
            return result;

        result.Capacity = items.Count;
        foreach (object? item in items)
        {
            if (item is Dictionary<string, object?> entry)
                result.Add(map(entry));
        }

        return result;
    }

    private static bool TryToInt32(object? value, out int result)
    {
        if (value is int number)
        {
            result = number;
            return true;
        }

        try
        {
            result = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = 0;
            return false;
        }
    }

    private static bool TryToInt64(object? value, out long result)
    {
        if (value is long number)
        {
            result = number;
            return true;
        }

        try
        {
            result = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = 0;
            return false;
        }
    }

    private static bool TryToDouble(object? value, out double result)
    {
        try
        {
            result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = 0;
            return false;
        }
    }
}