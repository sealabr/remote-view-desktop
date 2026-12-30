using System.Security.Cryptography;

namespace RemoteView;

internal static class InternalKey
{
    private static byte[]? _key;

    public static byte[] Key => _key ??= LoadOrCreate();

    public static string Fingerprint => Convert.ToHexString(SHA256.HashData(Key))[..16];

    public static byte[] Sign(byte[] nonce)
    {
        using var hmac = new HMACSHA256(Key);
        return hmac.ComputeHash(nonce);
    }

    public static bool Matches(byte[] nonce, byte[] signature)
    {
        var expected = Sign(nonce);
        return signature.Length == expected.Length && CryptographicOperations.FixedTimeEquals(signature, expected);
    }

    public static string Export() => Convert.ToHexString(Key);

    public static void Import(string value)
    {
        var text = value.Trim().Replace(" ", "").Replace("-", "");
        var key = Convert.FromHexString(text);
        if (key.Length != 32)
        {
            throw new InvalidOperationException("A chave interna precisa ter 64 caracteres.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(AppDataPath)!);
        File.WriteAllBytes(AppDataPath, key);
        try { File.WriteAllBytes(BesideExePath, key); } catch { }
        _key = key;
    }

    private static byte[] LoadOrCreate()
    {
        foreach (var path in new[] { BesideExePath, AppDataPath })
        {
            if (!File.Exists(path))
            {
                continue;
            }

            var existing = File.ReadAllBytes(path);
            if (existing.Length == 32)
            {
                return existing;
            }
        }

        var created = RandomNumberGenerator.GetBytes(32);
        Directory.CreateDirectory(Path.GetDirectoryName(AppDataPath)!);
        File.WriteAllBytes(AppDataPath, created);
        try { File.WriteAllBytes(BesideExePath, created); } catch { }
        return created;
    }

    private static string BesideExePath => Path.Combine(AppContext.BaseDirectory, "RemoteView.key");

    private static string AppDataPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RemoteView",
        "internal.key");
}
