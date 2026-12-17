using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Api.Tokens;

// The private key that signs login tokens. It never leaves this service.
public sealed class SigningKey
{
    public SigningKey(IConfiguration configuration)
    {
        var rsa = RSA.Create(2048);

        // Kept in a file, so people stay logged in after a restart.
        // Without a path (tests), the key lives only in memory.
        var path = configuration["Jwt:KeyPath"];
        if (!string.IsNullOrEmpty(path))
        {
            if (File.Exists(path))
            {
                rsa.ImportFromPem(File.ReadAllText(path));
            }
            else
            {
                File.WriteAllText(path, rsa.ExportPkcs8PrivateKeyPem());
            }
        }

        var publicKey = new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: false));
        var id = Base64UrlEncoder.Encode(publicKey.ComputeJwkThumbprint());

        publicKey.KeyId = id;
        PublicKey = JsonWebKeyConverter.ConvertFromRSASecurityKey(publicKey);
        Credentials = new SigningCredentials(
            new RsaSecurityKey(rsa) { KeyId = id }, SecurityAlgorithms.RsaSha256);
    }

    public SigningCredentials Credentials { get; }

    public JsonWebKey PublicKey { get; }
}
