using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using WebAuthAPI.Data;
using WebAuthAPI.Model;

namespace WebAuthAPI.Services
{
    // ══════════════════════════════════════════════════════════════
    // USER SERVICE
    // Responsabilité : gestion des utilisateurs et des refresh tokens
    //
    // ÉTAPES COUVERTES :
    //   Étape 1 — Créer un utilisateur (inscription)
    //   Étape 2 — Valider un utilisateur (login)
    //   Étape 5 — Sauvegarder le Refresh Token en BDD (hash uniquement)
    //   Étape 6 — Valider le Refresh Token (vérification hash + expiration)
    //   Étape 7 — Révoquer le Refresh Token (logout)
    // ══════════════════════════════════════════════════════════════
    public class UserService
    {
        private readonly MydbContext _context;

        // ── Injection du contexte Entity Framework
        public UserService(MydbContext context)
        {
            _context = context;
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 1 — INSCRIPTION : créer un utilisateur
        // ══════════════════════════════════════════════════════════
        // Appelé depuis le controller au endpoint POST /auth/inscription
        public async Task<User> CreateUser(string username, string password, string role)
        {
            // ── 1.1 Vérifier si le nom d'utilisateur est déjà pris
            var exists = await _context.Utilisateurs.AnyAsync(u => u.Username == username);
            if (exists)
                throw new Exception("Nom d'utilisateur déjà utilisé");

            // ── 1.2 Hasher le mot de passe avant stockage
            //        On ne stocke JAMAIS un mot de passe en clair
            var user = new User
            {
                Username     = username,
                PasswordHash = ComputePasswordHash(password), // hash bcrypt-like via SHA256
                Role         = role
            };

            // ── 1.3 Persister en BDD
            _context.Utilisateurs.Add(user);
            await _context.SaveChangesAsync();

            return user;
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 2 — LOGIN : valider les credentials
        // ══════════════════════════════════════════════════════════
        // Retourne l'utilisateur si valide, null sinon
        // Appelé depuis le controller au endpoint POST /auth/login
        public async Task<User?> ValidateUser(string username, string password)
        {
            // ── 2.1 Chercher l'utilisateur par son nom
            var user = await _context.Utilisateurs
                .FirstOrDefaultAsync(u => u.Username == username);

            if (user == null)
                return null;

            // ── 2.2 Comparer le hash du mot de passe fourni
            //        avec le hash stocké en BDD
            var hash = ComputePasswordHash(password);
            if (user.PasswordHash != hash)
                return null;

            return user;
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 5 — SAUVEGARDER LE REFRESH TOKEN EN BDD
        // ══════════════════════════════════════════════════════════
        // Appelé après le login ou le refresh
        // On ne stocke que le HASH, jamais la valeur brute
        public async Task SaveRefreshToken(int userId, string tokenHash, DateTime expiry)
        {
            // ── 5.1 Révoquer tous les anciens tokens de cet utilisateur
            //        (rotation : un seul token actif à la fois)
            var oldTokens = await _context.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();

            foreach (var old in oldTokens)
                old.RevokedAt = DateTime.UtcNow;

            // ── 5.2 Créer et persister le nouveau Refresh Token
            var refreshToken = new RefreshToken
            {
                UserId     = userId,
                TokenHash  = tokenHash,       // SHA-256 de la valeur brute
                ExpiresAt  = expiry,
                CreatedAt  = DateTime.UtcNow,
                RevokedAt  = null             // null = token actif
            };

            _context.RefreshTokens.Add(refreshToken);
            await _context.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 6 — VALIDER LE REFRESH TOKEN
        // ══════════════════════════════════════════════════════════
        // Appelé au endpoint POST /auth/refresh
        // Reçoit la valeur brute (depuis le cookie) → hash → cherche en BDD
        public async Task<User?> ValidateRefreshToken(string rawToken)
        {
            // ── 6.1 Hasher la valeur brute reçue du cookie
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
            var tokenHash = Convert.ToBase64String(hashBytes);

            // ── 6.2 Chercher le hash en BDD
            var storedToken = await _context.RefreshTokens
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

            // ── 6.3 Vérifications de validité
            if (storedToken == null)
                return null; // token inconnu

            if (storedToken.RevokedAt != null)
            {
                // ── DÉTECTION DE RÉUTILISATION
                // Un token révoqué est réutilisé → vol potentiel
                // Révoquer TOUS les tokens de l'utilisateur (sécurité maximale)
                await RevokeAllUserTokens(storedToken.UserId);
                return null;
            }

            if (storedToken.ExpiresAt < DateTime.UtcNow)
                return null; // token expiré

            return storedToken.User; // token valide → retourner l'utilisateur
        }

        // ══════════════════════════════════════════════════════════
        // ÉTAPE 7 — RÉVOQUER LE REFRESH TOKEN (logout)
        // ══════════════════════════════════════════════════════════
        // Appelé au endpoint POST /auth/logout
        public async Task RevokeRefreshToken(string rawToken)
        {
            // ── 7.1 Hasher le token reçu du cookie
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
            var tokenHash = Convert.ToBase64String(hashBytes);

            // ── 7.2 Chercher et révoquer en BDD
            var storedToken = await _context.RefreshTokens
                .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.RevokedAt == null);

            if (storedToken != null)
            {
                storedToken.RevokedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
        }

        // ══════════════════════════════════════════════════════════
        // MÉTHODE PRIVÉE — Révoquer tous les tokens d'un utilisateur
        // ══════════════════════════════════════════════════════════
        // Utilisé en cas de détection de réutilisation d'un token révoqué
        private async Task RevokeAllUserTokens(int userId)
        {
            var tokens = await _context.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();

            foreach (var t in tokens)
                t.RevokedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════
        // MÉTHODE PRIVÉE — Hasher un mot de passe en SHA-256
        // ══════════════════════════════════════════════════════════
        // En production → préférer BCrypt (NuGet : BCrypt.Net-Next)
        // SHA-256 est utilisé ici pour rester cohérent avec le projet
        private static string ComputePasswordHash(string password)
        {
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(hashBytes);
        }
    }
}
