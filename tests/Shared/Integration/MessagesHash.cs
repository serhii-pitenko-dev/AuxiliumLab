using System.Security.Cryptography;
using Aisandbox.Training.V1;
using Google.Protobuf;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// One value for everything that Host has sent to the trainer: who decides, every number of the input, every reward and every end.
/// The expected values come from the commit before a feature, with the same actions of the scripted trainer.
/// </summary>
internal static class MessagesHash
{
    public static string Calculate(IEnumerable<HostMessage> messages)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var message in messages)
        {
            var bytes = message.ToByteArray();
            hash.AppendData(BitConverter.GetBytes(bytes.Length));
            hash.AppendData(bytes);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, 16));
    }
}
