using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SEUtilityTools.API.Yaml
{
    public static class YamlConfig
    {
        private static readonly Lock _initLock = new();
        private static ISerializer? _serializer;
        private static IDeserializer? _deserializer;

        public static ISerializer Serializer
        {
            get
            {
                Init();
                return _serializer!;
            }
        }

        public static IDeserializer Deserializer
        {
            get
            {
                Init();
                return _deserializer!;
            }
        }

        public static void Init()
        {
            if (_serializer is not null && _deserializer is not null)
                return;

            lock (_initLock)
            {
                _serializer = new SerializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .WithDefaultScalarStyle(ScalarStyle.SingleQuoted)
                    .Build();

                _deserializer = new DeserializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();
            }
        }
    }
}