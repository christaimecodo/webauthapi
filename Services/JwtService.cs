using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace WebAuthAPI.Services
{
    // ══════════════════════════════════════════════════════════════
    // MODÈLE DE RETOUR — regroupe les deux tokens générés
    // ══════════════════════════════════════════════════════════════
    public class TokenResult
    {
        // JWT signé → retourné dans le corps JSON de la réponse
        public string AccessToken { get; set; } = string.Empty;

        // Valeur brute du Refresh Token → placée dans le cookie HttpOnly
        // NE JAMAIS stocker cette valeur en BDD
        public string RefreshTokenRaw { get; set; } = string.Empty;

        // Hash SHA-256 du Refresh Token → stocké en BDD
        // On ne stocke jamais la valeur brute, seulement son hash
        public string RefreshTokenHash { get; set; } = string.Empty;

        // Date d'expiration du Refresh Token → stockée en BDD
        public DateTime RefreshTokenExpiry { get; set; }
    }

    // ══════════════════════════════════════════════════════════════
    // JWT SERVICE
    // Responsabilité : générer et signer les tokens JWT
    //
    // ÉTAPES COUVERTES :
    //   Étape 2 — Générer l'Access Token (JWT signé, courte durée)
    //   Étape 3 — Générer le Refresh Token (aléatoire + hashé)
    //   Étape 4 — Exposer une méthode combinée pour le controller
    // ══════════════════════════════════════════════════════════════
    public class JwtService
    {
        private readonly IConfiguration _config;

        // ── Injection de la configuration (appsettings.json section "Jwt")
        public JwtService(IConfiguration config)
        {
            _config = config;
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 2 — GÉNÉRER L'ACCESS TOKEN
        // ══════════════════════════════════════════════════════════
        // Retourne un JWT signé contenant les claims de l'utilisateur
        // Durée courte → définie dans appsettings.json "DurationInMinutes"
        public string GenerateAccessToken(string username, string role = "user")
        {
            var jwtSettings = _config.GetSection("Jwt");

            // ── 2.1 Définir les claims embarqués dans le token
            //        Les claims sont lisibles par le client (base64)
            //        mais non falsifiables (signature)
            var claims = new[]
            {
                // Identifiant principal de l'utilisateur
                new Claim(JwtRegisteredClaimNames.Sub, username),

                // Nom d'utilisateur (lu par ClaimTypes.Name côté MVC)
                new Claim(ClaimTypes.Name, username),

                // Rôle → utilisé par [Authorize(Roles = "admin")]
                new Claim(ClaimTypes.Role, role),

                // Identifiant unique du token → permet la révocation ciblée
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),

                // Date d'émission en Unix timestamp
                new Claim(
                    JwtRegisteredClaimNames.Iat,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
                    ClaimValueTypes.Integer64)
            };

            // ── 2.2 Construire la clé de signature symétrique (HS256)
            var key = new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(jwtSettings["Key"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            // ── 2.3 Construire le token JWT
            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: jwtSettings["Audience"],
                claims: claims,
                // Le token n'est pas valide avant maintenant
                notBefore: DateTime.UtcNow,
                // Expiration = maintenant + DurationInMinutes
                expires: DateTime.UtcNow.AddMinutes(
                                        Convert.ToDouble(jwtSettings["DurationInMinutes"])),
                signingCredentials: creds
            );

            // ── 2.4 Sérialiser le token en string (header.payload.signature)
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 3 — GÉNÉRER LE REFRESH TOKEN
        // ══════════════════════════════════════════════════════════
        // Retourne un tuple (valeur brute, hash, expiration)
        // La valeur brute → cookie HttpOnly
        // Le hash         → BDD (jamais la valeur brute)
        public (string raw, string hash, DateTime expiry) GenerateRefreshToken()
        {
            var jwtSettings = _config.GetSection("Jwt");

            // ── 3.1 Générer 64 octets aléatoires cryptographiquement sécurisés
            var randomBytes = RandomNumberGenerator.GetBytes(64);
            var rawToken = Convert.ToBase64String(randomBytes);

            // ── 3.2 Hasher la valeur brute en SHA-256
            //        C'est CE HASH qui sera stocké en BDD
            //        Si la BDD est compromise → les tokens restent inutilisables
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
            var tokenHash = Convert.ToBase64String(hashBytes);

            // ── 3.3 Calculer la date d'expiration depuis la config
            //var expiry = DateTime.UtcNow.AddDays(
            //    Convert.ToDouble(jwtSettings["RefreshTokenDurationInDays"]));
            // Si tu veux des minutes → tu changes le code ET le nom du paramètre
            var expiry = DateTime.UtcNow.AddMinutes(
                Convert.ToDouble(jwtSettings["RefreshTokenDurationInMinutes"]));

            return (rawToken, tokenHash, expiry);
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 4 — MÉTHODE COMBINÉE (utilisée dans le controller)
        // ══════════════════════════════════════════════════════════
        // Génère Access Token + Refresh Token en une seule opération
        // Le controller appellera uniquement cette méthode
        public TokenResult GenerateTokens(string username, string role = "user")
        {
            // ── 4.1 Générer l'Access Token
            var accessToken = GenerateAccessToken(username, role);

            // ── 4.2 Générer le Refresh Token
            var (raw, hash, expiry) = GenerateRefreshToken();

            // ── 4.3 Retourner les deux dans un objet structuré
            return new TokenResult
            {
                AccessToken        = accessToken,
                RefreshTokenRaw    = raw,       // → cookie HttpOnly
                RefreshTokenHash   = hash,      // → BDD
                RefreshTokenExpiry = expiry     // → BDD
            };
        }
    }
}
