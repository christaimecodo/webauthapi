using Microsoft.AspNetCore.Mvc;
using WebAuthAPI.DTOs;
using WebAuthAPI.Services;

namespace WebAuthAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserService _userService;
        private readonly JwtService _jwtService;   // ← AJOUT

        public AuthController(UserService userService, JwtService jwtService)
        {
            _userService = userService;
            _jwtService  = jwtService;   // ← AJOUT
        }

        // ══════════════════════════════════════════════════════════
        // INSCRIPTION
        // ══════════════════════════════════════════════════════════
        [HttpPost("Inscription")]
        public async Task<IActionResult> Inscription([FromBody] UserCreateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var newUser = await _userService.CreateUser(
                    dto.Username,
                    dto.Password,
                    dto.Role);

                return StatusCode(201, new
                {
                    message = "Utilisateur créé avec succès",
                    username = newUser.Username,
                    role = newUser.Role
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // ══════════════════════════════════════════════════════════
        // LOGIN
        // PROBLÈME CORRIGÉ : retournait seulement un message texte
        //                    → doit retourner l'accessToken en JSON
        //                    + placer le refreshToken en cookie HttpOnly
        // ══════════════════════════════════════════════════════════
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] UserLoginDto user)
        {
            // ── 1. Valider les credentials
            var userDb = await _userService.ValidateUser(user.Username, user.Password);
            if (userDb == null)
                return Unauthorized(new { message = "Identifiants invalides" });

            // ── 2. Générer Access Token + Refresh Token
            var tokens = _jwtService.GenerateTokens(userDb.Username, userDb.Role);

            // ── 3. Sauvegarder le hash du Refresh Token en BDD
            await _userService.SaveRefreshToken(
                userDb.Id,
                tokens.RefreshTokenHash,
                tokens.RefreshTokenExpiry);

            // ── 4. Placer le Refresh Token brut dans un cookie HttpOnly
            Response.Cookies.Append("refreshToken", tokens.RefreshTokenRaw, new CookieOptions
            {
                HttpOnly = true,                          // inaccessible au JS
                Secure   = true,                          // HTTPS uniquement
                SameSite = SameSiteMode.Strict,           // protection CSRF
                Expires  = tokens.RefreshTokenExpiry
            });

            // ── 5. Retourner l'Access Token dans le corps JSON
            //       Le client MVC le stocke en session mémoire
            return Ok(new { accessToken = tokens.AccessToken });
        }

        // ══════════════════════════════════════════════════════════
        // REFRESH
        // Renouvelle l'Access Token via le cookie Refresh Token
        // ══════════════════════════════════════════════════════════
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh()
        {
            // ── 1. Lire le Refresh Token depuis le cookie HttpOnly
            var rawToken = Request.Cookies["refreshToken"];
            if (string.IsNullOrEmpty(rawToken))
                return Unauthorized(new { message = "Refresh token manquant" });

            // ── 2. Valider le token (hash + expiration + révocation)
            var userDb = await _userService.ValidateRefreshToken(rawToken);
            if (userDb == null)
                return Unauthorized(new { message = "Refresh token invalide ou expiré" });

            // ── 3. Générer de nouveaux tokens (rotation)
            var tokens = _jwtService.GenerateTokens(userDb.Username, userDb.Role);

            // ── 4. Sauvegarder le nouveau hash en BDD (révoque l'ancien)
            await _userService.SaveRefreshToken(
                userDb.Id,
                tokens.RefreshTokenHash,
                tokens.RefreshTokenExpiry);

            // ── 5. Mettre à jour le cookie avec le nouveau Refresh Token
            Response.Cookies.Append("refreshToken", tokens.RefreshTokenRaw, new CookieOptions
            {
                HttpOnly = true,
                Secure   = true,
                SameSite = SameSiteMode.Strict,
                Expires  = tokens.RefreshTokenExpiry
            });

            // ── 6. Retourner le nouvel Access Token
            return Ok(new { accessToken = tokens.AccessToken });
        }

        // ══════════════════════════════════════════════════════════
        // LOGOUT
        // Révoque le Refresh Token + supprime le cookie
        // ══════════════════════════════════════════════════════════
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            // ── 1. Lire le cookie
            var rawToken = Request.Cookies["refreshToken"];

            if (!string.IsNullOrEmpty(rawToken))
                // ── 2. Révoquer en BDD
                await _userService.RevokeRefreshToken(rawToken);

            // ── 3. Supprimer le cookie côté client
            Response.Cookies.Delete("refreshToken");

            return Ok(new { message = "Déconnexion réussie" });
        }
    }
}

