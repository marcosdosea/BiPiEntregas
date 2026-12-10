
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

        public SolicitacaoEntregaService(
            BiPiEntregasContext context)
        {
            _context = context;
        }

        // ==========================================
        // CSU01 - CRIAR SOLICITAÇÃO
        // ==========================================

        public uint Create(Solicitacaoentrega solicitacaoEntrega)
        {
            solicitacaoEntrega.ValorFrete = CalculateShipping(solicitacaoEntrega.Peso);
            return GravarSolicitacao(solicitacaoEntrega);
        }

        public uint Confirmar(Solicitacaoentrega solicitacao, ResultadoRota rota,
            decimal valorCotado, string metodoPagamento)
        {
            var frete = CalcularEntrega(rota.DistanciaKm, solicitacao.Dimensoes, pico: false).Total;
            if (frete != valorCotado)
                throw new InvalidOperationException("O frete mudou. Calcule a rota novamente.");

            if (metodoPagamento is not ("P" or "C"))
                throw new ArgumentException("Selecione Pix ou cartão.", nameof(metodoPagamento));

            solicitacao.ValorFrete = frete;
            solicitacao.Pagamentos.Add(new Pagamento
            {
                Tipo = metodoPagamento,
                Valor = frete,
                Status = "P"
            });

            return GravarSolicitacao(solicitacao);
        }

        private uint GravarSolicitacao(Solicitacaoentrega solicitacao)
        {
            solicitacao.Status = STATUS_PENDENTE;
            solicitacao.DataCriacao = DateTime.Now;
            solicitacao.IdEntregador = null;

            _context.Solicitacaoentregas.Add(solicitacao);
            _context.SaveChanges();

            return solicitacao.Id;
        }

        // ==========================================
        // CSU01 - CANCELAR SOLICITAÇÃO
        // ==========================================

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

        // ==========================================
        // CSU01 - EDITAR SOLICITAÇÃO
        // ==========================================

        public void Edit(Solicitacaoentrega solicitacaoEntrega)
        {
            if (solicitacaoEntrega.Status != STATUS_PENDENTE)
            {
                throw new InvalidOperationException(
                    "Só é possível alterar solicitações aguardando entregador.");
            }

            // Temporário: mantém a compatibilidade
            // com a regra antiga do projeto.
            solicitacaoEntrega.ValorFrete =
                CalculateShipping(solicitacaoEntrega.Peso);

            _context.Solicitacaoentregas.Update(solicitacaoEntrega);
            _context.SaveChanges();
        }

        // ==========================================
        // CONSULTAS GERAIS
        // ==========================================

        public Solicitacaoentrega? Get(uint id)
        {
            return _context.Solicitacaoentregas.Find(id);
        }

        public IEnumerable<Solicitacaoentrega> GetAll()
        {
            return _context.Solicitacaoentregas
                .AsNoTracking()
                .ToList();
        }

        // ==========================================
        // CSU05 - ENTREGAS DO SOLICITANTE
        // ==========================================

        public IEnumerable<Solicitacaoentrega> GetBySolicitante(
            uint idSolicitante)
        {
            return _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s => s.IdSolicitante == idSolicitante)
                .OrderByDescending(s => s.DataCriacao)
                .ToList();
        }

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

        // ==========================================
        // ENTREGAS DISPONÍVEIS AO ENTREGADOR
        // ==========================================

        public IEnumerable<Solicitacaoentrega>
            GetPendingForDelivery(uint idEntregador)
        {
            EnsureApprovedDeliveryProfile(idEntregador);

            return _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s =>
                    s.Status == STATUS_PENDENTE &&
                    s.IdEntregador == null)
                .OrderBy(s => s.DataCriacao)
                .ToList();
        }

        // ==========================================
        // ACEITAR SOLICITAÇÃO
        // ==========================================

        public void AcceptDeliveryRequest(
            uint idSolicitacao,
            uint idEntregador)
        {
            if (idSolicitacao == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(idSolicitacao));
            }

            EnsureApprovedDeliveryProfile(idEntregador);

            var solicitacao =
                _context.Solicitacaoentregas.Find(idSolicitacao);

            if (solicitacao == null)
            {
                throw new KeyNotFoundException(
                    "Solicitação não encontrada.");
            }

            if (solicitacao.Status != STATUS_PENDENTE ||
                solicitacao.IdEntregador != null)
            {
                throw new InvalidOperationException(
                    "Esta solicitação não está mais disponível.");
            }

            solicitacao.IdEntregador = idEntregador;
            solicitacao.Status = "EM_ANDAMENTO";

            _context.SaveChanges();
        }

        // ==========================================
        // VALIDAR PERFIL DO ENTREGADOR
        // ==========================================

        private void EnsureApprovedDeliveryProfile(
            uint idEntregador)
        {
            if (idEntregador == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(idEntregador));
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

            if (!possuiPerfilEntregadorAtivo &&
                !cadastroAntigoAtivo)
            {
                throw new InvalidOperationException(
                    "É necessário possuir um perfil de entregador aprovado.");
            }
        }

        // ==========================================
        // CSU06 - HISTÓRICO DE ENTREGAS
        // ==========================================

        public IEnumerable<Solicitacaoentrega> GetHistory(
            uint idPessoa,
            string perfil,
            DateTime? dataInicio = null,
            DateTime? dataFim = null,
            string? status = null)
        {
            var query = CreateHistoryQuery(
                idPessoa,
                perfil);

            if (dataInicio.HasValue &&
                dataFim.HasValue &&
                dataInicio.Value.Date > dataFim.Value.Date)
            {
                throw new ArgumentException(
                    "A data inicial não pode ser posterior à data final.");
            }

            // Filtro pela data inicial
            if (dataInicio.HasValue)
            {
                var inicio = dataInicio.Value.Date;

                query = query.Where(s =>
                    s.DataCriacao >= inicio);
            }

            // Filtro pela data final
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

            // Filtro pelo status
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

            return query
                .OrderByDescending(s => s.DataCriacao)
                .ThenByDescending(s => s.Id)
                .ToList();
        }

        // ==========================================
        // CSU06 - DETALHES DO HISTÓRICO
        // ==========================================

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

        // ==========================================
        // CONSULTA AUXILIAR DO HISTÓRICO
        // ==========================================

        private IQueryable<Solicitacaoentrega>
            CreateHistoryQuery(
                uint idPessoa,
                string perfil)
        {
            if (idPessoa == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(idPessoa));
            }

            var query = _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s =>
                    s.Status == "CONCLUIDA" ||
                    s.Status == STATUS_CANCELADA);

            return perfil?.Trim().ToUpperInvariant() switch
            {
                "S" => query.Where(s =>
                    s.IdSolicitante == idPessoa),

                "E" => query.Where(s =>
                    s.IdEntregador == idPessoa),

                _ => throw new ArgumentException(
                    "Perfil inválido para consulta do histórico.",
                    nameof(perfil))
            };
        }

        // ==========================================
        // CSU01 - NOVO CÁLCULO DO FRETE
        // ==========================================
        // Regra:
        // Taxa base: R$ 4,00
        // Por km: R$ 1,50
        // Pequeno: R$ 0,00
        // Médio: R$ 3,00
        // Grande: R$ 6,00
        // Horário de pico: +30%
        // Frete mínimo: R$ 7,00
        // Comissão da plataforma: 20%

        public (
            decimal Total,
            decimal Aplicativo,
            decimal Entregador
        ) CalcularEntrega(
            decimal distanciaKm,
            string tamanho,
            bool pico)
        {
            if (distanciaKm < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(distanciaKm),
                    "A distância não pode ser negativa.");
            }

            decimal adicionalTamanho =
                tamanho?.Trim().ToLowerInvariant() switch
                {
                    "pequeno" => 0m,
                    "medio" or "médio" => 3m,
                    "grande" => 6m,
                    "extragrande" => 9m,

                    _ => throw new ArgumentException(
                        "Tamanho de embalagem inválido.")
                };

            const decimal taxaBase = 4.00m;
            const decimal valorPorKm = 1.50m;
            const decimal freteMinimo = 7.00m;
            const decimal percentualComissao = 0.20m;

            decimal total =
                taxaBase +
                (distanciaKm * valorPorKm) +
                adicionalTamanho;

            if (pico)
            {
                total *= 1.30m;
            }

            total = Math.Max(total, freteMinimo);

            total = Math.Round(
                total,
                2,
                MidpointRounding.AwayFromZero);

            decimal aplicativo = Math.Round(
                total * percentualComissao,
                2,
                MidpointRounding.AwayFromZero);

            decimal entregador = total - aplicativo;

            return (
                Total: total,
                Aplicativo: aplicativo,
                Entregador: entregador
            );
        }

        // ==========================================
        // CÁLCULO ANTIGO DO FRETE
        // ==========================================
        // Mantido para compatibilidade temporária
        // com Create, Edit e outros métodos existentes.

        public decimal CalculateShipping(decimal peso)
        {
            if (peso <= 0)
            {
                throw new ArgumentException(
                    "O peso deve ser maior que zero.",
                    nameof(peso));
            }

            return Math.Round(
                TAXA_BASE_FRETE +
                (peso * VALOR_POR_KG),
                2);
        }

        // ==========================================
        // CSU05 - AVALIAR ENTREGA
        // ==========================================

        public void Assess(
            uint id,
            byte nota,
            string? comentario)
        {
            throw new NotImplementedException(
                "Avaliação ainda não disponível: faltam as colunas no banco de dados.");
        }

        // ==========================================
        // CSU05 - REPORTAR PROBLEMA
        // ==========================================

        public void ReportProblem(
            uint id,
            string descricao)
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
