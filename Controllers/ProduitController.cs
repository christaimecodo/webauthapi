using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAuthAPI.DTOs;
using WebAuthAPI.Services;

namespace WebAuthAPI.Controllers
{
    // ══════════════════════════════════════════════════════════════
    // PRODUIT CONTROLLER — API REST
    //
    // PRINCIPE DTO :
    //   Reçoit : CreateProduitDto (POST) / UpdateProduitDto (PUT)
    //   Retourne : ProduitDto (jamais l'entité Produit directement)
    //
    // MATRICE DES ACCÈS :
    //   GET    → user, manager, admin
    //   POST   → manager, admin
    //   PUT    → manager, admin
    //   DELETE → admin
    // ══════════════════════════════════════════════════════════════
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ProduitController : ControllerBase
    {
        private readonly ProduitService _produitService;

        public ProduitController(ProduitService produitService)
        {
            _produitService = produitService;
        }

        // ══════════════════════════════════════════════════════════
        // GET ALL — retourne IEnumerable<ProduitDto>
        // ══════════════════════════════════════════════════════════
        [HttpGet]
        [Authorize(Roles = "user,manager,admin")]
        public async Task<IActionResult> GetAll()
        {
            // ── Le service retourne déjà des DTOs
            var produits = await _produitService.GetAllProduit();
            return Ok(produits);
        }

        // ══════════════════════════════════════════════════════════
        // GET BY ID — retourne ProduitDto
        // ══════════════════════════════════════════════════════════
        [HttpGet("{id}")]
        [Authorize(Roles = "user,manager,admin")]
        public async Task<IActionResult> GetById(int id)
        {
            var produit = await _produitService.GetByIdAsync(id);

            if (produit == null)
                return NotFound(new { message = "Produit introuvable" });

            return Ok(produit); // ← ProduitDto
        }

        // ══════════════════════════════════════════════════════════
        // CREATE — reçoit CreateProduitDto, retourne ProduitDto
        // ══════════════════════════════════════════════════════════
        [HttpPost]
        [Authorize(Roles = "manager,admin")]
        public async Task<IActionResult> Create([FromBody] CreateProduitDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // ── Le service mappe DTO → Produit en interne
            var created = await _produitService.CreateAsync(dto);

            // ── 201 Created avec le DTO retourné
            return StatusCode(201, created);
        }

        // ══════════════════════════════════════════════════════════
        // UPDATE — reçoit UpdateProduitDto, retourne ProduitDto
        // ══════════════════════════════════════════════════════════
        [HttpPut("{id}")]
        [Authorize(Roles = "manager,admin")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateProduitDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var updated = await _produitService.UpdateAsync(id, dto);

            if (updated == null)
                return NotFound(new { message = "Produit introuvable" });

            return Ok(updated); // ← ProduitDto
        }

        // ══════════════════════════════════════════════════════════
        // DELETE — retourne message de confirmation
        // ══════════════════════════════════════════════════════════
        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var success = await _produitService.DeleteAsync(id);

            if (!success)
                return NotFound(new { message = "Produit introuvable" });

            return Ok(new { message = "Produit supprimé avec succès" });
        }
    }
}
