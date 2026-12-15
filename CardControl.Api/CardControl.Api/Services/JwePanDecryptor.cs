
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CardControl.Api.Services;

public class JwePanDecryptor
{
    private readonly string _privateKeyPath;

    public JwePanDecryptor(IConfiguration configuration,
                           IWebHostEnvironment environment)
    {
        var configuredPath = configuration["Encryption:PrivateKeyPath"]
            ?? throw new InvalidOperationException("Private key path is missing.");


       

        var candidate = Path.GetFullPath(
            configuredPath, environment.ContentRootPath);

        Console.WriteLine("API Content Root: " + environment.ContentRootPath);
        Console.WriteLine("Private Key Path: " + candidate);
        Console.WriteLine("Private Key Exists: " + File.Exists(candidate));

        if (File.Exists(candidate))
        {
            _privateKeyPath = candidate;
            return;
        }

        // Find the starter folder when the API project is nested.
        var directory = new DirectoryInfo(environment.ContentRootPath);

        while (directory != null)
        {
            var keyPath = Path.Combine(
                directory.FullName,
                ".dev-keys",
                "bank-dev-1.private.pem");

            if (File.Exists(keyPath))
            {
                _privateKeyPath = keyPath;
                return;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException(
            "Bank development private key was not found.");
    }

    public string Decrypt(string compactJwe)
    {
        var parts = compactJwe.Split('.');

        if (parts.Length != 5)
            throw new CryptographicException("Invalid encrypted PAN.");

        using var header = JsonDocument.Parse(
    DecodeBase64Url(parts[0]));

        var root = header.RootElement;

        if (root.GetProperty("alg").GetString() != "RSA-OAEP-256" ||
            root.GetProperty("enc").GetString() != "A256GCM")
        {
            throw new CryptographicException("Unsupported JWE algorithm.");
        }


        byte[] encryptedKey = DecodeBase64Url(parts[1]);
        byte[] iv = DecodeBase64Url(parts[2]);
        byte[] ciphertext = DecodeBase64Url(parts[3]);
        byte[] tag = DecodeBase64Url(parts[4]);

        byte[]? cek = null;
        byte[]? plaintext = null;

        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(File.ReadAllText(_privateKeyPath));

            cek = rsa.Decrypt(
                encryptedKey,
                RSAEncryptionPadding.OaepSHA256);

            if (cek.Length != 32 || iv.Length != 12 || tag.Length != 16)
                throw new CryptographicException("Invalid encrypted PAN.");

            plaintext = new byte[ciphertext.Length];

            using var aes = new AesGcm(cek, 16);

            byte[] additionalAuthenticatedData =
                Encoding.ASCII.GetBytes(parts[0]);

            aes.Decrypt(
                iv,
                ciphertext,
                tag,
                plaintext,
                additionalAuthenticatedData);

            var pan = Encoding.UTF8.GetString(plaintext);

            if (pan.Length < 12 || pan.Length > 19 ||
                !pan.All(char.IsDigit))
            {
                throw new CryptographicException("Invalid encrypted PAN.");
            }

            return pan;
        }
        catch (Exception ex) when (
            ex is CryptographicException ||
            ex is FormatException ||
            ex is JsonException)
        {
            throw new CryptographicException(
                "Unable to decrypt the supplied PAN.");
        }
        finally
        {
            if (cek != null)
                CryptographicOperations.ZeroMemory(cek);

            if (plaintext != null)
                CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(
            base64.Length + (4 - base64.Length % 4) % 4, '=');

        return Convert.FromBase64String(base64);
    }
}
