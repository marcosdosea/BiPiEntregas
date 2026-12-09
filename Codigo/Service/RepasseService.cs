using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Service
{
    // Consultar ganhos e pedir repasse
    public class RepasseService : IRepasseService
    {
        private readonly BiPiEntregasContext _context;

        private const string ENTREGA_CONCLUIDA = "CONCLUIDA";

        // Status do repasse (enum da coluna status da tabela repasse)
        private const string REPASSE_SOLICITADO = "S";
        private const string REPASSE_PAGO = "P";

        // Valor mínimo de cada pedido de repasse.
        public const decimal VALOR_MINIMO_REPASSE = 10.00m;

        public RepasseService(BiPiEntregasContext context)
        {
            _context = context;
        }

        // Consulta as entregas concluídas pelo entregador no período,
        // o total ganho, o total já repassado e o saldo disponível.
        public ResumoGanhos ConsultarGanhos(
            uint idEntregador,
            DateTime? dataInicio = null,
            DateTime? dataFim = null)
        {
            EnsureApprovedDeliveryProfile(idEntregador);

            if (dataInicio.HasValue &&
                dataFim.HasValue &&
                dataInicio.Value.Date > dataFim.Value.Date)
            {
                throw new ArgumentException(
                    "A data inicial não pode ser posterior à data final.");
            }

            var query = QueryEntregasConcluidas(idEntregador);

            if (dataInicio.HasValue)
            {
                var inicio = dataInicio.Value.Date;

                query = query.Where(s => s.DataCriacao >= inicio);
            }

            if (dataFim.HasValue && dataFim.Value.Date < DateTime.MaxValue.Date)
            {
                var limiteExclusivo = dataFim.Value.Date.AddDays(1);

                query = query.Where(s => s.DataCriacao < limiteExclusivo);
            }

            var entregas = query
                .OrderByDescending(s => s.DataCriacao)
                .ThenByDescending(s => s.Id)
                .ToList();

            var totalGanho = GetTotalGanho(idEntregador);
            var totalRepassado = GetTotalRepassado(idEntregador);

            return new ResumoGanhos
            {
                Entregas = entregas,
                TotalPeriodo = entregas.Sum(s => s.ValorFrete),
                TotalGanho = totalGanho,
                TotalRepassado = totalRepassado,
                SaldoDisponivel = totalGanho - totalRepassado
            };
        }

        // Saldo = fretes das entregas concluídas - repasses solicitados ou pagos.
        // Repasses recusados voltam para o saldo.
        public decimal GetSaldoDisponivel(uint idEntregador)
        {
            EnsureApprovedDeliveryProfile(idEntregador);

            return GetTotalGanho(idEntregador) - GetTotalRepassado(idEntregador);
        }

        // Registra o pedido de saque para uma conta bancária do entregador.
        // O valor deve ser de no mínimo VALOR_MINIMO_REPASSE e não pode passar do saldo.
        public uint SolicitarRepasse(uint idEntregador, uint idDadosBancario, decimal valor)
        {
            EnsureApprovedDeliveryProfile(idEntregador);

            if (valor < VALOR_MINIMO_REPASSE)
            {
                throw new ArgumentException(
                    "O valor mínimo para repasse é R$ " +
                    VALOR_MINIMO_REPASSE.ToString("N2", new System.Globalization.CultureInfo("pt-BR")) + ".",
                    nameof(valor));
            }

            var contaDoEntregador = _context.Dadosbancarios.Any(d =>
                d.Id == idDadosBancario &&
                d.IdPessoa == idEntregador);

            if (!contaDoEntregador)
            {
                throw new KeyNotFoundException(
                    "Conta bancária não encontrada.");
            }

            var saldo = GetTotalGanho(idEntregador) - GetTotalRepassado(idEntregador);

            if (valor > saldo)
            {
                throw new InvalidOperationException(
                    "O valor solicitado é maior que o saldo disponível.");
            }

            var repasse = new Repasse
            {
                Valor = Math.Round(valor, 2),
                DataSolicitacao = DateTime.Now,
                Status = REPASSE_SOLICITADO,
                IdEntregador = idEntregador,
                IdDadosBancario = idDadosBancario
            };

            _context.Repasses.Add(repasse);
            _context.SaveChanges();

            return repasse.Id;
        }

        // Lista os repasses do entregador, do mais recente para o mais antigo.
        public IEnumerable<Repasse> GetRepasses(uint idEntregador)
        {
            if (idEntregador == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(idEntregador));
            }

            return _context.Repasses
                .AsNoTracking()
                .Include(r => r.IdDadosBancarioNavigation)
                    .ThenInclude(d => d.IdBancoNavigation)
                .Where(r => r.IdEntregador == idEntregador)
                .OrderByDescending(r => r.DataSolicitacao)
                .ThenByDescending(r => r.Id)
                .ToList();
        }

        // Cadastra uma conta bancária para receber os repasses.
        public uint CadastrarContaBancaria(Dadosbancario dadosBancario)
        {
            EnsureApprovedDeliveryProfile(dadosBancario.IdPessoa);

            dadosBancario.Agencia = SomenteDigitos(dadosBancario.Agencia);
            dadosBancario.CpfTitular = SomenteDigitos(dadosBancario.CpfTitular);
            dadosBancario.Conta = (dadosBancario.Conta ?? string.Empty).Trim();
            dadosBancario.NomeTitular = (dadosBancario.NomeTitular ?? string.Empty).Trim();
            dadosBancario.TipoConta = (dadosBancario.TipoConta ?? string.Empty).Trim().ToUpperInvariant();

            if (dadosBancario.Agencia.Length == 0 || dadosBancario.Agencia.Length > 10)
            {
                throw new ArgumentException("Agência inválida.", nameof(dadosBancario.Agencia));
            }

            if (dadosBancario.Conta.Length == 0 || dadosBancario.Conta.Length > 20)
            {
                throw new ArgumentException("Conta inválida.", nameof(dadosBancario.Conta));
            }

            if (dadosBancario.NomeTitular.Length == 0 || dadosBancario.NomeTitular.Length > 50)
            {
                throw new ArgumentException("Nome do titular inválido.", nameof(dadosBancario.NomeTitular));
            }

            if (dadosBancario.CpfTitular.Length != 11)
            {
                throw new ArgumentException("CPF do titular inválido.", nameof(dadosBancario.CpfTitular));
            }

            if (dadosBancario.TipoConta != "C" && dadosBancario.TipoConta != "P")
            {
                throw new ArgumentException("Tipo de conta inválido.", nameof(dadosBancario.TipoConta));
            }

            if (!_context.Bancos.Any(b => b.Id == dadosBancario.IdBanco))
            {
                throw new KeyNotFoundException("Banco não encontrado.");
            }

            _context.Dadosbancarios.Add(dadosBancario);
            _context.SaveChanges();

            return dadosBancario.Id;
        }

        public IEnumerable<Dadosbancario> GetContasBancarias(uint idEntregador)
        {
            if (idEntregador == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(idEntregador));
            }

            return _context.Dadosbancarios
                .AsNoTracking()
                .Include(d => d.IdBancoNavigation)
                .Where(d => d.IdPessoa == idEntregador)
                .OrderBy(d => d.Id)
                .ToList();
        }

        public IEnumerable<Banco> GetBancos()
        {
            return _context.Bancos
                .AsNoTracking()
                .OrderBy(b => b.Nome)
                .ToList();
        }

        private IQueryable<Solicitacaoentrega> QueryEntregasConcluidas(uint idEntregador)
        {
            return _context.Solicitacaoentregas
                .AsNoTracking()
                .Where(s =>
                    s.IdEntregador == idEntregador &&
                    s.Status == ENTREGA_CONCLUIDA);
        }

        private decimal GetTotalGanho(uint idEntregador)
        {
            return QueryEntregasConcluidas(idEntregador)
                .Select(s => s.ValorFrete)
                .ToList()
                .Sum();
        }

        private decimal GetTotalRepassado(uint idEntregador)
        {
            return _context.Repasses
                .AsNoTracking()
                .Where(r =>
                    r.IdEntregador == idEntregador &&
                    (r.Status == REPASSE_SOLICITADO || r.Status == REPASSE_PAGO))
                .Select(r => r.Valor)
                .ToList()
                .Sum();
        }

        private static string SomenteDigitos(string? valor)
        {
            return new string((valor ?? string.Empty).Where(char.IsDigit).ToArray());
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
    }
}
