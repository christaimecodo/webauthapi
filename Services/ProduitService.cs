using Microsoft.EntityFrameworkCore;
using WebAuthAPI.Data;
using WebAuthAPI.DTOs;
using WebAuthAPI.Model;

namespace WebAuthAPI.Services
{
    // ══════════════════════════════════════════════════════════════
    // PRODUIT SERVICE
    // Responsabilité : accès BDD + mapping Produit ↔ DTO
    //
    // PRINCIPE DTO :
    //   Entrée  : CreateProduitDto / UpdateProduitDto (depuis le controller)
    //   Sortie  : ProduitDto (vers le controller → client)
    //   Entité  : Produit (jamais exposée directement à l'extérieur)
    // ══════════════════════════════════════════════════════════════
    public class ProduitService
    {
        private readonly MydbContext _context;

        public ProduitService(MydbContext context)
        {
            _context = context;
        }

        // ── Mapping Produit → ProduitDto (réutilisé dans toutes les méthodes)
        private static ProduitDto ToDto(Produit p) => new ProduitDto
        {
            Id    = p.Id,
            Nom   = p.Nom,
            Prix  = p.Prix,
            Stock = p.Stock
        };

        // ══════════════════════════════════════════════════════════
        // GET ALL → retourne ProduitDto[]
        // ══════════════════════════════════════════════════════════
        public async Task<IEnumerable<ProduitDto>> GetAllProduit()
        {
            var produits = await _context.Produits.ToListAsync();

            // ── Mapper chaque entité en DTO avant de retourner
            return produits.Select(ToDto);
        }

        // ══════════════════════════════════════════════════════════
        // GET BY ID → retourne ProduitDto ou null
        // ══════════════════════════════════════════════════════════
        public async Task<ProduitDto?> GetByIdAsync(int id)
        {
            var produit = await _context.Produits
                .FirstOrDefaultAsync(p => p.Id == id);

            // ── Retourner null si introuvable (controller gère le 404)
            return produit == null ? null : ToDto(produit);
        }

        // ══════════════════════════════════════════════════════════
        // CREATE → reçoit CreateProduitDto, retourne ProduitDto
        // ══════════════════════════════════════════════════════════
        public async Task<ProduitDto> CreateAsync(CreateProduitDto dto)
        {
            // ── Mapper DTO → entité
            var produit = new Produit
            {
                Nom   = dto.Nom,
                Prix  = dto.Prix,
                Stock = dto.Stock
            };

            _context.Produits.Add(produit);
            await _context.SaveChangesAsync();

            // ── Retourner le DTO avec l'Id généré par la BDD
            return ToDto(produit);
        }

        // ══════════════════════════════════════════════════════════
        // UPDATE → reçoit UpdateProduitDto, retourne ProduitDto ou null
        // ══════════════════════════════════════════════════════════
        public async Task<ProduitDto?> UpdateAsync(int id, UpdateProduitDto dto)
        {
            var existing = await _context.Produits
                .FirstOrDefaultAsync(p => p.Id == id);

            if (existing == null)
                return null;

            // ── Mapper les champs du DTO vers l'entité existante
            existing.Nom   = dto.Nom;
            existing.Prix  = dto.Prix;
            existing.Stock = dto.Stock;

            await _context.SaveChangesAsync();

            return ToDto(existing);
        }

        // ══════════════════════════════════════════════════════════
        // DELETE → retourne true si supprimé, false si introuvable
        // ══════════════════════════════════════════════════════════
        public async Task<bool> DeleteAsync(int id)
        {
            var produit = await _context.Produits
                .FirstOrDefaultAsync(p => p.Id == id);

            if (produit == null)
                return false;

            _context.Produits.Remove(produit);
            await _context.SaveChangesAsync();

            return true;
        }
    }
}
