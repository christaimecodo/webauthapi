using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using WebAuthAPI.Data;
using WebAuthAPI.Services;

// ══════════════════════════════════════════════════════════════════
// PROGRAM.CS — Point d'entrée de l'API
//
// ÉTAPES COUVERTES :
//   Étape A — Enregistrer les services dans le conteneur DI
//   Étape B — Configurer le middleware JWT (validation des tokens)
//   Étape C — Configurer le pipeline HTTP
// ══════════════════════════════════════════════════════════════════

var builder = WebApplication.CreateBuilder(args);

// ── Lecture de la section "Jwt" depuis appsettings.json
var jwtSettings = builder.Configuration.GetSection("Jwt");

// ══════════════════════════════════════════════════════════════════
// ÉTAPE A — ENREGISTREMENT DES SERVICES (Injection de dépendances)
// ══════════════════════════════════════════════════════════════════

// ── A.1 Entity Framework → accès BDD SQL Server
builder.Services.AddDbContext<MydbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// ── A.2 Services métier
builder.Services.AddScoped<UserService>();     // gestion utilisateurs + refresh tokens
builder.Services.AddScoped<JwtService>();      // génération access token + refresh token
builder.Services.AddScoped<ProduitService>();  // logique métier produits

// ══════════════════════════════════════════════════════════════════
// ÉTAPE B — CONFIGURATION DE L'AUTHENTIFICATION JWT
// ══════════════════════════════════════════════════════════════════

// ── B.1 Déclarer le schéma d'authentification par défaut
builder.Services.AddAuthentication(options =>
{
    // Schéma utilisé par défaut pour authentifier les requêtes entrantes
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;

    // Schéma utilisé en cas d'échec d'authentification (retourne 401)
    options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
})

// ── B.2 Configurer la validation du token JWT
.AddJwtBearer(options =>
{
    // Forcer HTTPS en production (false uniquement en développement local)
    options.RequireHttpsMetadata = bool.Parse(
        jwtSettings["RequireHttpsMetadata"] ?? "true");

    // Sauvegarder le token dans AuthenticationProperties
    // → permet de le récupérer via HttpContext.GetTokenAsync("access_token")
    options.SaveToken = true;

    // ── B.3 Paramètres de validation du token
    options.TokenValidationParameters = new TokenValidationParameters
    {
        // Vérifier que l'Issuer du token correspond à notre API
        ValidateIssuer           = true,
        ValidIssuer              = jwtSettings["Issuer"],

        // Vérifier que l'Audience correspond à notre client
        ValidateAudience         = true,
        ValidAudience            = jwtSettings["Audience"],

        // Vérifier que le token n'est pas expiré
        ValidateLifetime         = true,

        // Vérifier la signature avec notre clé secrète
        ValidateIssuerSigningKey = true,
        IssuerSigningKey         = new SymmetricSecurityKey(
                                       Encoding.UTF8.GetBytes(jwtSettings["Key"]!)),

        // Tolérance d'écart d'horloge entre serveurs
        // 0 = strict (recommandé OWASP)
        ClockSkew                = TimeSpan.FromSeconds(
                                       double.Parse(jwtSettings["ClockSkewInSeconds"] ?? "0"))
    };

    // ── B.4 Événements JWT (logs et gestion d'erreurs)
    options.Events = new JwtBearerEvents
    {
        // Token invalide ou expiré → log de l'erreur
        OnAuthenticationFailed = context =>
        {
            if (context.Exception is SecurityTokenExpiredException)
                context.Response.Headers["Token-Expired"] = "true";
            return Task.CompletedTask;
        },

        // Token validé avec succès → on peut y accéder si besoin
        OnTokenValidated = context =>
        {
            // Ici on pourrait vérifier une blacklist de tokens (jti)
            return Task.CompletedTask;
        }
    };
});

// ── B.5 Autorisation (lecture des rôles depuis les claims JWT)
builder.Services.AddAuthorization();

// ══════════════════════════════════════════════════════════════════
// SWAGGER avec support JWT (pour tester depuis Swagger UI)
// ══════════════════════════════════════════════════════════════════
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Déclarer le schéma de sécurité Bearer dans Swagger
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme       = "Bearer",
        BearerFormat = "JWT",
        In           = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description  = "Entrez votre token JWT ici (sans le préfixe Bearer)"
    });
    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id   = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ══════════════════════════════════════════════════════════════════
// ÉTAPE C — PIPELINE HTTP (ordre obligatoire)
// ══════════════════════════════════════════════════════════════════
var app = builder.Build();

// ── C.1 Swagger uniquement en développement
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// ── C.2 Redirection HTTPS
app.UseHttpsRedirection();

// ── C.3 Authentication AVANT Authorization (ordre critique)
//        UseAuthentication → lit et valide le token JWT
//        UseAuthorization  → vérifie les droits ([Authorize])
app.UseAuthentication(); // ← NOUVEAU : manquait dans l'original
app.UseAuthorization();

// ── C.4 Routage des controllers
app.MapControllers();

app.Run();
