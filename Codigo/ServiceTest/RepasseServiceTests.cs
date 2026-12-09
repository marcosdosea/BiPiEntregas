using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Service;

namespace ServiceTest
{
    // Testes do Consultar ganhos e pedir repasse.
    [TestClass]
    public class RepasseServiceTests
    {
        private BiPiEntregasContext context = null!;
        private IRepasseService repasseService = null!;

        private const uint ID_ENTREGADOR = 10;
        private const uint ID_OUTRO_ENTREGADOR = 20;
        private const uint ID_CONTA = 1;

        [TestInitialize]
        public void Inicializar()
        {
            var opcoes = new DbContextOptionsBuilder<BiPiEntregasContext>()
                .UseInMemoryDatabase($"BiPiEntregas_{Guid.NewGuid()}")
                .Options;

            context = new BiPiEntregasContext(opcoes);
            repasseService = new RepasseService(context);

            context.Bancos.Add(new Banco { Id = 1, Nome = "Banco do Brasil" });
            AdicionarEntregador(ID_ENTREGADOR, "A");
            AdicionarEntregador(ID_OUTRO_ENTREGADOR, "A");

            context.Dadosbancarios.Add(new Dadosbancario
            {
                Id = ID_CONTA,
                IdPessoa = ID_ENTREGADOR,
                IdBanco = 1,
                Agencia = "1234",
                Conta = "56789-0",
                NomeTitular = "Entregador 10",
                CpfTitular = "00000000010",
                TipoConta = "C"
            });

            // Entregas do entregador: duas concluídas em novembro, uma em dezembro,
            // uma em andamento e uma cancelada (estas duas não contam).
            context.Solicitacaoentregas.AddRange(
                NovaEntrega(1, ID_ENTREGADOR, "CONCLUIDA", 20m, new DateTime(2026, 11, 10)),
                NovaEntrega(2, ID_ENTREGADOR, "CONCLUIDA", 30m, new DateTime(2026, 11, 25)),
                NovaEntrega(3, ID_ENTREGADOR, "CONCLUIDA", 50m, new DateTime(2026, 12, 5)),
                NovaEntrega(4, ID_ENTREGADOR, "EM_ANDAMENTO", 40m, new DateTime(2026, 12, 6)),
                NovaEntrega(5, ID_ENTREGADOR, "CANCELADA", 15m, new DateTime(2026, 12, 7)),
                NovaEntrega(6, ID_OUTRO_ENTREGADOR, "CONCLUIDA", 99m, new DateTime(2026, 12, 5)));

            context.SaveChanges();
        }

        [TestCleanup]
        public void Finalizar()
        {
            context.Dispose();
        }

        private void AdicionarEntregador(uint id, string statusPerfil)
        {
            var pessoa = new Pessoa
            {
                Id = id,
                Nome = $"Entregador {id}",
                Cpf = id.ToString().PadLeft(11, '0'),
                Email = $"entregador{id}@example.com",
                Telefone = "79999999999",
                DataNascimento = new DateTime(2000, 1, 1),
                Papel = "S",
                Status = "A"
            };

            pessoa.PessoaPerfis.Add(new PessoaPerfil
            {
                IdPessoa = id,
                Papel = "E",
                Status = statusPerfil,
                Pessoa = pessoa
            });

            context.Pessoas.Add(pessoa);
        }

        private static Solicitacaoentrega NovaEntrega(
            uint id, uint idEntregador, string status, decimal frete, DateTime data)
        {
            return new Solicitacaoentrega
            {
                Id = id,
                IdSolicitante = 1,
                IdEntregador = idEntregador,
                RuaOrigem = "Rua A",
                NumeroOrigem = "1",
                BairroOrigem = "Centro",
                CidadeOrigem = "Aracaju",
                CepOrigem = "49000000",
                RuaDestino = "Rua B",
                NumeroDestino = "2",
                BairroDestino = "Centro",
                CidadeDestino = "Itabaiana",
                CepDestino = "49500000",
                DescricaoItem = "Caixa",
                Peso = 1,
                Dimensoes = "Pequeno",
                ValorFrete = frete,
                Status = status,
                DataCriacao = data
            };
        }

        // ---------- CONSULTAR GANHOS ----------

        [TestMethod]
        public void ConsultarGanhos_SemPeriodo_DeveSomarSomenteEntregasConcluidasDoEntregador()
        {
            var resumo = repasseService.ConsultarGanhos(ID_ENTREGADOR);

            Assert.HasCount(3, resumo.Entregas);
            Assert.AreEqual(100m, resumo.TotalPeriodo);
            Assert.AreEqual(100m, resumo.TotalGanho);
            Assert.AreEqual(0m, resumo.TotalRepassado);
            Assert.AreEqual(100m, resumo.SaldoDisponivel);
        }

        [TestMethod]
        public void ConsultarGanhos_ComPeriodo_DeveFiltrarEntregasEManterTotalGeral()
        {
            var resumo = repasseService.ConsultarGanhos(
                ID_ENTREGADOR,
                new DateTime(2026, 11, 1),
                new DateTime(2026, 11, 30));

            Assert.HasCount(2, resumo.Entregas);
            Assert.AreEqual(50m, resumo.TotalPeriodo);
            Assert.AreEqual(100m, resumo.TotalGanho);
        }

        [TestMethod]
        public void ConsultarGanhos_DataFinal_DeveIncluirODiaInteiro()
        {
            var resumo = repasseService.ConsultarGanhos(
                ID_ENTREGADOR,
                new DateTime(2026, 12, 5),
                new DateTime(2026, 12, 5));

            Assert.HasCount(1, resumo.Entregas);
            Assert.AreEqual(50m, resumo.TotalPeriodo);
        }

        [TestMethod]
        public void ConsultarGanhos_DeveRetornarEntregasMaisRecentesPrimeiro()
        {
            var resumo = repasseService.ConsultarGanhos(ID_ENTREGADOR);

            Assert.AreEqual(3u, resumo.Entregas[0].Id);
            Assert.AreEqual(1u, resumo.Entregas[2].Id);
        }

        [TestMethod]
        public void ConsultarGanhos_QuandoDataInicialMaiorQueFinal_DeveLancarArgumentException()
        {
            Assert.ThrowsExactly<ArgumentException>(() =>
                repasseService.ConsultarGanhos(
                    ID_ENTREGADOR,
                    new DateTime(2026, 12, 10),
                    new DateTime(2026, 12, 1)));
        }

        [TestMethod]
        public void ConsultarGanhos_QuandoPerfilEntregadorNaoAprovado_DeveLancarInvalidOperationException()
        {
            AdicionarEntregador(30, "P");
            context.SaveChanges();

            Assert.ThrowsExactly<InvalidOperationException>(() =>
                repasseService.ConsultarGanhos(30));
        }

        [TestMethod]
        public void ConsultarGanhos_QuandoIdZero_DeveLancarArgumentOutOfRangeException()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                repasseService.ConsultarGanhos(0));
        }

        // ---------- SALDO ----------

        [TestMethod]
        public void GetSaldoDisponivel_DeveDescontarRepassesSolicitadosEPagosMasNaoRecusados()
        {
            context.Repasses.AddRange(
                new Repasse { Id = 1, IdEntregador = ID_ENTREGADOR, IdDadosBancario = ID_CONTA, Valor = 20m, Status = "S", DataSolicitacao = DateTime.Now },
                new Repasse { Id = 2, IdEntregador = ID_ENTREGADOR, IdDadosBancario = ID_CONTA, Valor = 30m, Status = "P", DataSolicitacao = DateTime.Now },
                new Repasse { Id = 3, IdEntregador = ID_ENTREGADOR, IdDadosBancario = ID_CONTA, Valor = 40m, Status = "R", DataSolicitacao = DateTime.Now });
            context.SaveChanges();

            var saldo = repasseService.GetSaldoDisponivel(ID_ENTREGADOR);

            Assert.AreEqual(50m, saldo);
        }

        // ---------- SOLICITAR REPASSE ----------

        [TestMethod]
        public void SolicitarRepasse_QuandoValido_DeveRegistrarRepasseSolicitadoEReduzirSaldo()
        {
            var id = repasseService.SolicitarRepasse(ID_ENTREGADOR, ID_CONTA, 60m);

            var repasse = context.Repasses.Find(id);

            Assert.IsNotNull(repasse);
            Assert.AreEqual("S", repasse.Status);
            Assert.AreEqual(60m, repasse.Valor);
            Assert.AreEqual(ID_CONTA, repasse.IdDadosBancario);
            Assert.IsNull(repasse.DataPagamento);
            Assert.AreEqual(40m, repasseService.GetSaldoDisponivel(ID_ENTREGADOR));
        }

        [TestMethod]
        public void SolicitarRepasse_QuandoValorIgualAoSaldo_DevePermitir()
        {
            repasseService.SolicitarRepasse(ID_ENTREGADOR, ID_CONTA, 100m);

            Assert.AreEqual(0m, repasseService.GetSaldoDisponivel(ID_ENTREGADOR));
        }

        [TestMethod]
        public void SolicitarRepasse_QuandoValorMaiorQueSaldo_DeveLancarInvalidOperationException()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                repasseService.SolicitarRepasse(ID_ENTREGADOR, ID_CONTA, 100.01m));

            Assert.AreEqual(0, context.Repasses.Count());
        }

        [TestMethod]
        public void SolicitarRepasse_QuandoValorAbaixoDoMinimo_DeveLancarArgumentException()
        {
            Assert.ThrowsExactly<ArgumentException>(() =>
                repasseService.SolicitarRepasse(ID_ENTREGADOR, ID_CONTA, 9.99m));
        }

        [TestMethod]
        public void SolicitarRepasse_QuandoContaDeOutroEntregador_DeveLancarKeyNotFoundException()
        {
            Assert.ThrowsExactly<KeyNotFoundException>(() =>
                repasseService.SolicitarRepasse(ID_OUTRO_ENTREGADOR, ID_CONTA, 50m));
        }

        [TestMethod]
        public void SolicitarRepasse_QuandoContaNaoExiste_DeveLancarKeyNotFoundException()
        {
            Assert.ThrowsExactly<KeyNotFoundException>(() =>
                repasseService.SolicitarRepasse(ID_ENTREGADOR, 999, 50m));
        }

        [TestMethod]
        public void GetRepasses_DeveRetornarSomenteDoEntregadorDoMaisRecente()
        {
            context.Repasses.AddRange(
                new Repasse { Id = 1, IdEntregador = ID_ENTREGADOR, IdDadosBancario = ID_CONTA, Valor = 10m, Status = "P", DataSolicitacao = new DateTime(2026, 11, 1) },
                new Repasse { Id = 2, IdEntregador = ID_ENTREGADOR, IdDadosBancario = ID_CONTA, Valor = 20m, Status = "S", DataSolicitacao = new DateTime(2026, 12, 1) });
            context.SaveChanges();

            var repasses = repasseService.GetRepasses(ID_ENTREGADOR).ToList();

            Assert.HasCount(2, repasses);
            Assert.AreEqual(2u, repasses[0].Id);
            Assert.IsEmpty(repasseService.GetRepasses(ID_OUTRO_ENTREGADOR));
        }

        // ---------- CONTA BANCÁRIA ----------

        private static Dadosbancario NovaConta(uint idPessoa) => new()
        {
            IdPessoa = idPessoa,
            IdBanco = 1,
            Agencia = "0001",
            Conta = "12345-6",
            NomeTitular = "Entregador 20",
            CpfTitular = "000.000.000-20",
            TipoConta = "p"
        };

        [TestMethod]
        public void CadastrarContaBancaria_QuandoValida_DeveSalvarComCpfSomenteDigitosETipoMaiusculo()
        {
            var id = repasseService.CadastrarContaBancaria(NovaConta(ID_OUTRO_ENTREGADOR));

            var conta = context.Dadosbancarios.Find(id);

            Assert.IsNotNull(conta);
            Assert.AreEqual("00000000020", conta.CpfTitular);
            Assert.AreEqual("P", conta.TipoConta);
            Assert.HasCount(1, repasseService.GetContasBancarias(ID_OUTRO_ENTREGADOR));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoCpfInvalido_DeveLancarArgumentException()
        {
            var conta = NovaConta(ID_OUTRO_ENTREGADOR);
            conta.CpfTitular = "123";

            Assert.ThrowsExactly<ArgumentException>(() =>
                repasseService.CadastrarContaBancaria(conta));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoTipoInvalido_DeveLancarArgumentException()
        {
            var conta = NovaConta(ID_OUTRO_ENTREGADOR);
            conta.TipoConta = "X";

            Assert.ThrowsExactly<ArgumentException>(() =>
                repasseService.CadastrarContaBancaria(conta));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoBancoNaoExiste_DeveLancarKeyNotFoundException()
        {
            var conta = NovaConta(ID_OUTRO_ENTREGADOR);
            conta.IdBanco = 999;

            Assert.ThrowsExactly<KeyNotFoundException>(() =>
                repasseService.CadastrarContaBancaria(conta));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoNaoEhEntregadorAprovado_DeveLancarInvalidOperationException()
        {
            AdicionarEntregador(30, "P");
            context.SaveChanges();

            Assert.ThrowsExactly<InvalidOperationException>(() =>
                repasseService.CadastrarContaBancaria(NovaConta(30)));
        }
    }
}
