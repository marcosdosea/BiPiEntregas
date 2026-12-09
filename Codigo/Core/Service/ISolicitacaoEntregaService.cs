
using System;
using System.Collections.Generic;

namespace Core.Service
{
    public interface ISolicitacaoEntregaService
    {
        // CSU01 - Manter Solicitação de Entrega
        uint Create(Solicitacaoentrega solicitacaoEntrega);
        void Edit(Solicitacaoentrega solicitacaoEntrega);
        void Delete(uint id);
        Solicitacaoentrega? Get(uint id);
        IEnumerable<Solicitacaoentrega> GetAll();

        decimal CalculateShipping(decimal peso);

        // CSU05 - Acompanhar Entrega
        void Assess(uint id, byte nota, string? comentario);
        void ReportProblem(uint id, string descricao);

        IEnumerable<Solicitacaoentrega> GetBySolicitante(
            uint idSolicitante);

        Solicitacaoentrega? GetByIdAndSolicitante(
            uint idSolicitacao,
            uint idSolicitante);

        IEnumerable<Solicitacaoentrega> GetPendingForDelivery(uint idEntregador);

        void AcceptDeliveryRequest(uint idSolicitacao, uint idEntregador);

        // CSU06 - Consultar Histórico
        IEnumerable<Solicitacaoentrega> GetHistory(
            uint idPessoa,
            string perfil,
            DateTime? dataInicio = null,
            DateTime? dataFim = null,
            string? status = null);

        Solicitacaoentrega? GetHistoryDetails(
            uint idSolicitacao,
            uint idPessoa,
            string perfil);

        // Cancelar com estorno: cancela a solicitação e estorna os pagamentos dela
        int CancelWithRefund(uint id);
        IEnumerable<Pagamento> GetRefundablePayments(uint id);
    }
}
