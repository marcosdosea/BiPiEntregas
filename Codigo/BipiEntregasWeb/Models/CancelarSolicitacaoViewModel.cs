namespace BipiEntregasWeb.Models
{
    // Dados exibidos na tela de cancelamento com estorno.
    // Não é uma entidade: só junta a solicitação e o resumo do estorno para a view.
    public class CancelarSolicitacaoViewModel
    {
        public SolicitacaoEntregaViewModel Solicitacao { get; set; } = new();

        public int QuantidadePagamentosEstorno { get; set; }

        public decimal ValorEstorno { get; set; }
    }
}
