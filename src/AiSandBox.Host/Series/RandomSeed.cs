using System.Security.Cryptography;

namespace AiSandBox.Host.Series;

/// <summary>The seed of a request that has none.</summary>
internal static class RandomSeed
{
    public static long Create() => BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long)));
}
