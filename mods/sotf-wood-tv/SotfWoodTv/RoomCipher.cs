using System.Security.Cryptography;
using System.Text;

namespace SotfWoodTv;

/// <summary>
/// End-to-end protection for the public relay. The room code never leaves the PC: it is stretched into
/// an AES-256-GCM key plus an unguessable relay topic, so the relay (or anyone who finds the topic)
/// can neither read, forge nor modify messages.
/// </summary>
public sealed class RoomCipher
{
    private const string Prefix = "stv2.";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int Iterations = 200_000;
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789"; // no look-alike characters

    public const int MinCodeLength = 12;
    public const int MaxCodeLength = 48;

    private readonly byte[] _key;
    private readonly byte[] _topicBytes;

    public string Topic { get; }

    public RoomCipher(string roomCode)
    {
        var material = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(roomCode), Encoding.UTF8.GetBytes("SotfWoodTv/room/v2"),
            Iterations, HashAlgorithmName.SHA256, 48);
        _key = material[..32];
        Topic = "stv-" + Convert.ToHexString(material[32..]).ToLowerInvariant();
        _topicBytes = Encoding.UTF8.GetBytes(Topic);
    }

    /// <summary>New random code (~99 bits), e.g. "tv-ab3k-....".</summary>
    public static string NewRoomCode()
    {
        var sb = new StringBuilder("tv");
        for (int i = 0; i < 20; i++)
        {
            if (i % 5 == 0) sb.Append('-');
            sb.Append(Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]);
        }
        return sb.ToString();
    }

    /// <summary>Returns "" when the text is not usable as a room code.</summary>
    public static string NormalizeCode(string raw)
    {
        var code = (raw ?? "").Trim().ToLowerInvariant();
        bool valid = code.Length is >= MinCodeLength and <= MaxCodeLength &&
                     code.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_');
        return valid ? code : "";
    }

    public string Encrypt(string text)
    {
        var plain = Encoding.UTF8.GetBytes(text);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize), _topicBytes);
        return Prefix + Convert.ToBase64String(output);
    }

    public bool TryDecrypt(string payload, out string text)
    {
        text = null;
        if (payload == null || payload.Length > 8192 || !payload.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        try
        {
            var data = Convert.FromBase64String(payload[Prefix.Length..]);
            if (data.Length < NonceSize + TagSize) return false;
            var plain = new byte[data.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_key);
            aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize + TagSize), data.AsSpan(NonceSize, TagSize), plain, _topicBytes);
            text = Encoding.UTF8.GetString(plain);
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }
    }
}
