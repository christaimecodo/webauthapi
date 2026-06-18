using System.ComponentModel.DataAnnotations;

namespace WebAuthAPI.DTOs
{
    // ══════════════════════════════════════════════════════════════
    // DTO LECTURE — retourné par l'API dans les réponses JSON
    // Utilisé par : GetAll, GetById, Create (retour), Update (retour)
    // ══════════════════════════════════════════════════════════════
    public class ProduitDto
    {
        public int     Id    { get; set; }
        public string  Nom   { get; set; } = string.Empty;
        public decimal Prix  { get; set; }
        public int     Stock { get; set; }
    }

    // ══════════════════════════════════════════════════════════════
    // DTO CRÉATION — reçu dans le corps JSON du POST
    // Pas d'Id (généré par la BDD)
    // ══════════════════════════════════════════════════════════════
    public class CreateProduitDto
    {
        [Required(ErrorMessage = "Le nom est obligatoire.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Le nom doit contenir entre 2 et 100 caractères.")]
        public string Nom { get; set; } = string.Empty;

        [Range(0, double.MaxValue,
            ErrorMessage = "Le prix ne peut pas être négatif.")]
        public decimal Prix { get; set; }

        [Range(0, int.MaxValue,
            ErrorMessage = "Le stock ne peut pas être négatif.")]
        public int Stock { get; set; }
    }

    // ══════════════════════════════════════════════════════════════
    // DTO MODIFICATION — reçu dans le corps JSON du PUT
    // Id transmis dans la route, pas dans le body
    // ══════════════════════════════════════════════════════════════
    public class UpdateProduitDto
    {
        [Required(ErrorMessage = "Le nom est obligatoire.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Le nom doit contenir entre 2 et 100 caractères.")]
        public string Nom { get; set; } = string.Empty;

        [Range(0, double.MaxValue,
            ErrorMessage = "Le prix ne peut pas être négatif.")]
        public decimal Prix { get; set; }

        [Range(0, int.MaxValue,
            ErrorMessage = "Le stock ne peut pas être négatif.")]
        public int Stock { get; set; }
    }
}
