using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Ertad.Config;

/// <summary>Secret tokens of invitation and password links, and ids of checkouts. The database has only hashes of the link tokens.</summary>
public static class Tokens
{
    public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
