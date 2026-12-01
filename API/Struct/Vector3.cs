// -----------------------------------------------------------------------
// <copyright file="Vector3.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Struct
{
    public readonly struct Vector3(float x, float y, float z) : IBinSerializable<Vector3>, ILegacyBinSerializable<Vector3>
    {
        public float X { get; } = x;
        public float Y { get; } = y;
        public float Z { get; } = z;

        public readonly float Magnitude => MathF.Sqrt(X * X + Y * Y + Z * Z);

        public readonly Vector3 Normalize()
        {
            float mag = Magnitude;
            return mag == 0 ? new Vector3(0, 0, 0) : new Vector3(X / mag, Y / mag, Z / mag);
        }

        public static float Distance(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3 operator *(Vector3 v, float scalar) => new(v.X * scalar, v.Y * scalar, v.Z * scalar);
        public static Vector3 operator /(Vector3 v, float scalar) => new(v.X / scalar, v.Y / scalar, v.Z / scalar);

        public override readonly string ToString() => $"({X}, {Y}, {Z})";

        public void Write(ref BinWriter writer)
        {
            writer.WriteSingle(X);
            writer.WriteSingle(Y);
            writer.WriteSingle(Z);
        }

        public static Vector3 Read(ref BinReader reader) =>
            new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        public static Vector3 ReadLegacy(Dictionary<string, object?> members) => new(
            LegacyValues.GetSingle(members, "X"),
            LegacyValues.GetSingle(members, "Y"),
            LegacyValues.GetSingle(members, "Z")
        );
    }
}