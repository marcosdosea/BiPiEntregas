using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BipiEntregasWeb.Models
{
    public class DadosBancarioViewModel
    {
        public uint Id { get; set; }

        [Required(ErrorMessage = "Selecione o banco.")]
        [Range(1, int.MaxValue, ErrorMessage = "Selecione o banco.")]
        [Display(Name = "Banco")]
        public int IdBanco { get; set; }

        // C = Conta corrente, P = Conta poupança
        [Required(ErrorMessage = "Selecione o tipo de conta.")]
        [RegularExpression("^(C|P)$", ErrorMessage = "Selecione conta corrente ou poupança.")]
        [Display(Name = "Tipo de conta")]
        public string TipoConta { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a agência.")]
        [StringLength(10, ErrorMessage = "A agência deve ter no máximo 10 dígitos.")]
        [Display(Name = "Agência")]
        public string Agencia { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a conta.")]
        [StringLength(20, ErrorMessage = "A conta deve ter no máximo 20 caracteres.")]
        [Display(Name = "Conta")]
        public string Conta { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe o nome do titular.")]
        [StringLength(50, ErrorMessage = "O nome deve ter no máximo 50 caracteres.")]
        [Display(Name = "Nome do titular")]
        public string NomeTitular { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe o CPF do titular.")]
        [StringLength(14, ErrorMessage = "CPF inválido.")]
        [Display(Name = "CPF do titular")]
        public string CpfTitular { get; set; } = string.Empty;

        [ValidateNever]
        public string NomeBanco { get; set; } = string.Empty;

        // Preenchido pelo Controller para exibição.
        [ValidateNever]
        public List<SelectListItem> Bancos { get; set; } = new();
    }
}
