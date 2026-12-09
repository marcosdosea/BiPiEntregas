using System.ComponentModel.DataAnnotations;

namespace BipiEntregasWeb.Models
{
    public class RepasseViewModel
    {
        public uint Id { get; set; }

        [Display(Name = "Valor")]
        [DataType(DataType.Currency)]
        public decimal Valor { get; set; }

        [Display(Name = "Data da Solicitação")]
        public DateTime DataSolicitacao { get; set; }

        [Display(Name = "Data do Pagamento")]
        public DateTime? DataPagamento { get; set; }

        // S = Solicitado, P = Pago, R = Recusado
        [Display(Name = "Situação")]
        public string Status { get; set; } = string.Empty;

        public uint IdDadosBancario { get; set; }

        [Display(Name = "Conta")]
        public string Conta { get; set; } = string.Empty;
    }
}
