
using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Service
{
    public class SolicitacaoEntregaService : ISolicitacaoEntregaService
    {
        private readonly BiPiEntregasContext _context;

        private const string STATUS_PENDENTE = "PENDENTE";
        private const string STATUS_CANCELADA = "CANCELADA";

        // Status do pagamento (enum da coluna status da tabela pagamento)
        private const string PAGAMENTO_PENDENTE = "P";
        private const string PAGAMENTO_APROVADO = "A";
        private const string PAGAMENTO_ESTORNADO = "E";

        // Valores provisórios do frete.
        private const decimal TAXA_BASE_FRETE = 10.00m;
        private const decimal VALOR_POR_KG = 2.50m;

        public SolicitacaoEntregaService(BiPiEntregasContext context)
        {
            _context = context;
        }

        // CSU01 - Criar solicitação
        public uint Create(Solicitacaoentrega solicitacaoEntrega)
        {
            solicitacaoEntrega.Status = STATUS_PENDENTE;
            solicitacaoEntrega.DataCriacao = DateTime.Now;
            solicitacaoEntrega.IdEntregador = null;
            solicitacaoEntrega.ValorFrete =
                CalculateShipping(solicitacaoEntrega.Peso);

            _context.Solicitacaoentregas.Add(solicitacaoEntrega);
            _context.SaveChanges();

            return solicitacaoEntrega.Id;
        }

        // CSU01 - Cancelar solicitação pendente
        public void Delete(uint id)
        {
            var solicitacaoEntrega =
                _context.Solicitacaoentregas.Find(id);

            if (solicitacaoEntrega != null)
            {
                if (solicitacaoEntrega.Status != STATUS_PENDENTE)
                {
                    throw new InvalidOperationException(
                        "Só é possível cancelar solicitações aguardando entregador.");
                }

                solicitacaoEntrega.Status = STATUS_CANCELADA;
                _context.SaveChanges();
            }
        }

        // CSU01 - Editar solicitação
        public void Edit(Solicitacaoentrega solicitacaoEntrega)
        {
            if (solicitacaoEntrega.Status != STATUS_PENDENTE)
            {
                throw new InvalidOperationException(
                    "Só é possível alterar solicitações aguardando entregador.");
            }

            solicitacaoEntrega.ValorFrete =
                CalculateShipping(solicitacaoEntrega.Peso);

            _context.Solicitacaoentregas.Update(solicitacaoEntrega);
            _context.SaveChanges();
        }

        // Consulta geral por ID - compatibilidade
        public Solicitacaoentrega? Get(uint id)
        {
            return _context.Solicitacaoentregas.Find(id);
        }

        // Consulta geral - compatibilidade com Controller e testes
        public IEnumerable<Solicitacaoentrega> GetAll()
        {
            return _context.Solicitacaoentregas
                .AsNoTracking()
                .ToList();
        }

        // CSU05 - Consultar entregas de um solicitante
        public IEnumerable<Solicitacaoentrega> GetBySolicitante(
            uint idSolicitante)
        {
            return _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s => s.IdSolicitante == idSolicitante)
                .OrderByDescending(s => s.DataCriacao)
                .ToList();
        }

        // CSU05 - Consultar detalhes de uma entrega
        // pertencente ao solicitante informado
        public Solicitacaoentrega? GetByIdAndSolicitante(
            uint idSolicitacao,
            uint idSolicitante)
        {
            return _context.Solicitacaoentregas
                .AsNoTracking()
                .FirstOrDefault(s =>
                    s.Id == idSolicitacao &&
                    s.IdSolicitante == idSolicitante);
        }

        public IEnumerable<Solicitacaoentrega> GetPendingForDelivery(uint idEntregador)
        {
            EnsureApprovedDeliveryProfile(idEntregador);

            return _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s => s.Status == STATUS_PENDENTE && s.IdEntregador == null)
                .OrderBy(s => s.DataCriacao)
                .ToList();
        }

        public void AcceptDeliveryRequest(uint idSolicitacao, uint idEntregador)
        {
            if (idSolicitacao == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(idSolicitacao));
            }

            EnsureApprovedDeliveryProfile(idEntregador);

            var solicitacao = _context.Solicitacaoentregas.Find(idSolicitacao);

            if (solicitacao == null)
            {
                throw new KeyNotFoundException("Solicitação não encontrada.");
            }

            if (solicitacao.Status != STATUS_PENDENTE || solicitacao.IdEntregador != null)
            {
                throw new InvalidOperationException(
                    "Esta solicitação não está mais disponível.");
            }

            solicitacao.IdEntregador = idEntregador;
            solicitacao.Status = "EM_ANDAMENTO";

            _context.SaveChanges();
        }

        private void EnsureApprovedDeliveryProfile(uint idEntregador)
        {
            if (idEntregador == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(idEntregador));
            }

            var possuiPerfilEntregadorAtivo =
                _context.PessoaPerfis.Any(p =>
                    p.IdPessoa == idEntregador &&
                    p.Papel == "E" &&
                    p.Status == "A");

            var cadastroAntigoAtivo =
                _context.Pessoas.Any(p =>
                    p.Id == idEntregador &&
                    p.Papel == "E" &&
                    p.Status == "A");

            if (!possuiPerfilEntregadorAtivo && !cadastroAntigoAtivo)
            {
                throw new InvalidOperationException(
                    "É necessário possuir um perfil de entregador aprovado.");
            }
        }

        // CSU06 - CONSULTAR HISTÓRICO DE ENTREGAS

        // Consulta o histórico de um Solicitante ou Entregador.
        // Permite filtrar por período e status.
        public IEnumerable<Solicitacaoentrega> GetHistory(
            uint idPessoa,
            string perfil,
            DateTime? dataInicio = null,
            DateTime? dataFim = null,
            string? status = null)
        {
            var query = CreateHistoryQuery(idPessoa, perfil);

            // Verifica se o período informado é válido.
            if (dataInicio.HasValue &&
                dataFim.HasValue &&
                dataInicio.Value.Date > dataFim.Value.Date)
            {
                throw new ArgumentException(
                    "A data inicial não pode ser posterior à data final.");
            }

            // Filtra pela data inicial.
            if (dataInicio.HasValue)
            {
                var inicio = dataInicio.Value.Date;

                query = query.Where(s =>
                    s.DataCriacao >= inicio);
            }

            // Filtra pela data final, incluindo o dia inteiro.
            if (dataFim.HasValue)
            {
                var fim = dataFim.Value.Date;

                if (fim < DateTime.MaxValue.Date)
                {
                    var limiteExclusivo = fim.AddDays(1);

                    query = query.Where(s =>
                        s.DataCriacao < limiteExclusivo);
                }
            }

            // Filtra pelo status, quando informado.
            if (!string.IsNullOrWhiteSpace(status))
            {
                var statusNormalizado =
                    status.Trim().ToUpperInvariant();

                if (statusNormalizado != "CONCLUIDA" &&
                    statusNormalizado != STATUS_CANCELADA)
                {
                    throw new ArgumentException(
                        "Status inválido para o histórico.",
                        nameof(status));
                }

                query = query.Where(s =>
                    s.Status == statusNormalizado);
            }

            // Retorna as entregas mais recentes primeiro.
            return query
                .OrderByDescending(s => s.DataCriacao)
                .ThenByDescending(s => s.Id)
                .ToList();
        }

        // Consulta os detalhes de uma entrega do histórico,
        // respeitando o usuário e seu perfil.
        public Solicitacaoentrega? GetHistoryDetails(
            uint idSolicitacao,
            uint idPessoa,
            string perfil)
        {
            if (idSolicitacao == 0)
            {
                return null;
            }

            return CreateHistoryQuery(idPessoa, perfil)
                .FirstOrDefault(s =>
                    s.Id == idSolicitacao);
        }

        // Método auxiliar compartilhado pelas consultas do CSU06.
        // Restringe os registros ao usuário informado.
        private IQueryable<Solicitacaoentrega> CreateHistoryQuery(
            uint idPessoa,
            string perfil)
        {
            if (idPessoa == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(idPessoa));
            }

            // Apenas entregas em estados finais.
            var query = _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s =>
                    s.Status == "CONCLUIDA" ||
                    s.Status == STATUS_CANCELADA);

            return perfil?.Trim().ToUpperInvariant() switch
            {
                // Histórico do Solicitante.
                "S" => query.Where(s =>
                    s.IdSolicitante == idPessoa),

                // Histórico do Entregador.
                "E" => query.Where(s =>
                    s.IdEntregador == idPessoa),

                _ => throw new ArgumentException(
                    "Perfil inválido para consulta do histórico.",
                    nameof(perfil))
            };
        }

        // CSU01 - CALCULAR FRETE

        public decimal CalculateShipping(decimal peso)
        {
            if (peso <= 0)
            {
                throw new ArgumentException(
                    "O peso deve ser maior que zero.",
                    nameof(peso));
            }

            return Math.Round(
                TAXA_BASE_FRETE + (peso * VALOR_POR_KG), 2);
        }

        // CSU05 - Avaliar entrega
        // Pendente de estrutura no banco de dados
        public void Assess(uint id, byte nota, string? comentario)
        {
            throw new NotImplementedException(
                "Avaliação ainda não disponível: faltam as colunas no banco de dados.");
        }

        // CSU05 - Reportar problema
        // Pendente de estrutura no banco de dados
        public void ReportProblem(uint id, string descricao)
        {
            throw new NotImplementedException(
                "Registro de problema ainda não disponível: falta a coluna no banco de dados.");
        }

        // Cancelar a solicitação e estornar os pagamentos dela (CSU04 - A1 EstornarPagamento)
        // Só é possível cancelar solicitações aguardando entregador.
        // Pagamentos pendentes ou aprovados passam para Estornado (E) com a data do estorno.
        // Pagamentos recusados ou já estornados não são alterados.
        // Retorna a quantidade de pagamentos estornados.
        public int CancelWithRefund(uint id)
        {
            var solicitacaoEntrega = _context.Solicitacaoentregas.Find(id);

            if (solicitacaoEntrega is null)
            {
                throw new KeyNotFoundException("Solicitação não encontrada.");
            }

            if (solicitacaoEntrega.Status != STATUS_PENDENTE)
            {
                throw new InvalidOperationException(
                    "Só é possível cancelar solicitações aguardando entregador.");
            }

            var pagamentos = _context.Pagamentos
                .Where(p => p.IdSolicitacaoEntrega == id
                    && (p.Status == PAGAMENTO_PENDENTE || p.Status == PAGAMENTO_APROVADO))
                .ToList();

            var dataEstorno = DateTime.Now;

            foreach (var pagamento in pagamentos)
            {
                pagamento.Status = PAGAMENTO_ESTORNADO;
                pagamento.DataEstorno = dataEstorno;
            }

            solicitacaoEntrega.Status = STATUS_CANCELADA;

            // Um único SaveChanges: a solicitação e os estornos são gravados juntos.
            _context.SaveChanges();

            return pagamentos.Count;
        }

        // Listar os pagamentos da solicitação que serão estornados se ela for cancelada
        public IEnumerable<Pagamento> GetRefundablePayments(uint id)
        {
            return _context.Pagamentos
                .AsNoTracking()
                .Where(p => p.IdSolicitacaoEntrega == id
                    && (p.Status == PAGAMENTO_PENDENTE || p.Status == PAGAMENTO_APROVADO))
                .ToList();
        }
    }
}
