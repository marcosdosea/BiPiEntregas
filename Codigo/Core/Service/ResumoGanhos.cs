namespace Core.Service
{
    // Resumo dos ganhos do entregador em um período.
    public class ResumoGanhos
    {
        public IReadOnlyList<Solicitacaoentrega> Entregas { get; set; } = new List<Solicitacaoentrega>();

        // Soma dos fretes das entregas concluídas no período.
        public decimal TotalPeriodo { get; set; }

        // Soma de todos os fretes das entregas concluídas.
        public decimal TotalGanho { get; set; }

        // Soma dos repasses solicitados ou pagos.
        public decimal TotalRepassado { get; set; }

        // Valor que ainda pode ser solicitado.
        public decimal SaldoDisponivel { get; set; }
    }
}
