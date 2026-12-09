using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BipiEntregasWeb.Models
{
    public class SolicitarRepasseViewModel
    {
        [Required(ErrorMessage = "Selecione a conta bancária.")]
        [Range(1, uint.MaxValue, ErrorMessage = "Selecione a conta bancária.")]
        [Display(Name = "Conta bancária")]
        public uint IdDadosBancario { get; set; }

        [Range(0.01, 99999999, ErrorMessage = "Informe um valor maior que zero.")]
        [Display(Name = "Valor do repasse")]
        public decimal Valor { get; set; }

        // Preenchidos pelo Controller para exibição.
        [ValidateNever]
        public decimal SaldoDisponivel { get; set; }

        [ValidateNever]
        public List<SelectListItem> Contas { get; set; } = new();
    }
}
