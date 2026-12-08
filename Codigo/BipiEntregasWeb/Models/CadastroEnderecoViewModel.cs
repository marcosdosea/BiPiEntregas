
using System.ComponentModel.DataAnnotations;

namespace BipiEntregasWeb.Models
{
    public class CadastroEnderecoViewModel
    {
        [Required(ErrorMessage = "Informe o CEP.")]
        [RegularExpression(@"^\d{8}$",
            ErrorMessage = "O CEP deve conter 8 números.")]
        public string Cep { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a cidade.")]
        [StringLength(30)]
        public string Cidade { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a rua.")]
        [StringLength(100)]
        public string Rua { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe o número.")]
        [StringLength(10)]
        public string Numero { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Complemento { get; set; }
    }
}
