using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Interface
{
    public abstract class PageData
    {
        public byte[] ToBytes() => BinSerializer.Serialize((object)this);

        public static T FromBytes<T>(byte[] bytes) where T : PageData
            => BinSerializer.Deserialize<T>(bytes) ?? throw new InvalidDataException($"Deserialization of '{typeof(T).FullName}' returned null.");
    }
}
