using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Service;

namespace ServiceTest
{
    // Testes do Consultar ganhos.
    [TestClass]
    public class GanhosServiceTests
    {
        private BiPiEntregasContext context = null!;
        private IGanhosService ganhosService = null!;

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
            ganhosService = new GanhosService(context);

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
            var resumo = ganhosService.ConsultarGanhos(ID_ENTREGADOR);

            Assert.HasCount(3, resumo.Entregas);
            Assert.AreEqual(100m, resumo.TotalPeriodo);
            Assert.AreEqual(100m, resumo.TotalGanho);
        }

        [TestMethod]
        public void ConsultarGanhos_ComPeriodo_DeveFiltrarEntregasEManterTotalGeral()
        {
            var resumo = ganhosService.ConsultarGanhos(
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
            var resumo = ganhosService.ConsultarGanhos(
                ID_ENTREGADOR,
                new DateTime(2026, 12, 5),
                new DateTime(2026, 12, 5));

            Assert.HasCount(1, resumo.Entregas);
            Assert.AreEqual(50m, resumo.TotalPeriodo);
        }

        [TestMethod]
        public void ConsultarGanhos_DeveRetornarEntregasMaisRecentesPrimeiro()
        {
            var resumo = ganhosService.ConsultarGanhos(ID_ENTREGADOR);

            Assert.AreEqual(3u, resumo.Entregas[0].Id);
            Assert.AreEqual(1u, resumo.Entregas[2].Id);
        }

        [TestMethod]
        public void ConsultarGanhos_QuandoDataInicialMaiorQueFinal_DeveLancarArgumentException()
        {
            Assert.ThrowsExactly<ArgumentException>(() =>
                ganhosService.ConsultarGanhos(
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
                ganhosService.ConsultarGanhos(30));
        }

        [TestMethod]
        public void ConsultarGanhos_QuandoIdZero_DeveLancarArgumentOutOfRangeException()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                ganhosService.ConsultarGanhos(0));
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
            var id = ganhosService.CadastrarContaBancaria(NovaConta(ID_OUTRO_ENTREGADOR));

            var conta = context.Dadosbancarios.Find(id);

            Assert.IsNotNull(conta);
            Assert.AreEqual("00000000020", conta.CpfTitular);
            Assert.AreEqual("P", conta.TipoConta);
            Assert.HasCount(1, ganhosService.GetContasBancarias(ID_OUTRO_ENTREGADOR));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoCpfInvalido_DeveLancarArgumentException()
        {
            var conta = NovaConta(ID_OUTRO_ENTREGADOR);
            conta.CpfTitular = "123";

            Assert.ThrowsExactly<ArgumentException>(() =>
                ganhosService.CadastrarContaBancaria(conta));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoTipoInvalido_DeveLancarArgumentException()
        {
            var conta = NovaConta(ID_OUTRO_ENTREGADOR);
            conta.TipoConta = "X";

            Assert.ThrowsExactly<ArgumentException>(() =>
                ganhosService.CadastrarContaBancaria(conta));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoBancoNaoExiste_DeveLancarKeyNotFoundException()
        {
            var conta = NovaConta(ID_OUTRO_ENTREGADOR);
            conta.IdBanco = 999;

            Assert.ThrowsExactly<KeyNotFoundException>(() =>
                ganhosService.CadastrarContaBancaria(conta));
        }

        [TestMethod]
        public void CadastrarContaBancaria_QuandoNaoEhEntregadorAprovado_DeveLancarInvalidOperationException()
        {
            AdicionarEntregador(30, "P");
            context.SaveChanges();

            Assert.ThrowsExactly<InvalidOperationException>(() =>
                ganhosService.CadastrarContaBancaria(NovaConta(30)));
        }
    }
}
