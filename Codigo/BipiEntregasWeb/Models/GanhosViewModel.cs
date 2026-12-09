namespace BipiEntregasWeb.Models
{
    public class GanhosViewModel
    {
        public DateTime? DataInicio { get; set; }
        public DateTime? DataFim { get; set; }

        public List<SolicitacaoEntregaViewModel> Entregas { get; set; } = new();

        public decimal TotalPeriodo { get; set; }
        public decimal TotalGanho { get; set; }
        public decimal TotalRepassado { get; set; }
        public decimal SaldoDisponivel { get; set; }

        public List<RepasseViewModel> Repasses { get; set; } = new();
        public List<DadosBancarioViewModel> Contas { get; set; } = new();
    }
}
