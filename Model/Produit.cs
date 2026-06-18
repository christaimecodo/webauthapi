using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebAuthAPI.Model
{
    // ══════════════════════════════════════════════════════════════
    // MODÈLE PRODUIT
    //
    // CORRECTIONS :
    //   - Propriétés passées en public set (nécessaire pour EF Core
    //     et pour le mapping depuis les DTOs dans le service)
    //   - Constructeur public ajouté pour EF Core et les tests
    //   - Constructeur protégé conservé pour EF Core (convention)
    // ══════════════════════════════════════════════════════════════
    public class Produit
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required(ErrorMessage = "Le nom du produit est obligatoire.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Le nom doit contenir entre 2 et 100 caractères.")]
        public string Nom { get; set; } = string.Empty;

        [Range(0, double.MaxValue,
            ErrorMessage = "Le prix ne peut pas être négatif.")]
        public decimal Prix { get; set; }

        [Range(0, int.MaxValue,
            ErrorMessage = "Le stock ne peut pas être négatif.")]
        public int Stock { get; set; }

        // ── Constructeur vide requis par EF Core
        public Produit() { }
    }
}
