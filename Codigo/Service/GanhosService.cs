using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Service
{
    // Consultar ganhos do entregador
    public class GanhosService : IGanhosService
    {
        private readonly BiPiEntregasContext _context;

        private const string ENTREGA_CONCLUIDA = "CONCLUIDA";

        public GanhosService(BiPiEntregasContext context)
        {
            _context = context;
        }

        // Consulta as entregas concluídas pelo entregador no período
        // e o total ganho.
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

            return new ResumoGanhos
            {
                Entregas = entregas,
                TotalPeriodo = entregas.Sum(s => s.ValorFrete),
                TotalGanho = GetTotalGanho(idEntregador)
            };
        }

        // Cadastra uma conta bancária para receber os pagamentos.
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
