
using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Service;

namespace ServiceTest
{
    [TestClass]
    public class SolicitacaoEntregaServiceTests
    {
        private BiPiEntregasContext context = null!;
        private ISolicitacaoEntregaService serviceSolicitacaoEntrega = null!;

        [TestInitialize]
        public void Inicializar()
        {
            var nomeBanco = $"BiPiEntregas_{Guid.NewGuid()}";

            var opcoes =
                new DbContextOptionsBuilder<BiPiEntregasContext>()
                    .UseInMemoryDatabase(nomeBanco)
                    .Options;

            context = new BiPiEntregasContext(opcoes);

            serviceSolicitacaoEntrega = new SolicitacaoEntregaService(context);
        }

        [TestCleanup]
        public void Finalizar()
        {
            context.Dispose();
        }

        // Cria uma solicitação de entrega com dados válidos para os testes.
        private static Solicitacaoentrega NovaSolicitacao(uint id, string status = "PENDENTE")
        {
            return new Solicitacaoentrega
            {
                Id = id,
                IdSolicitante = 1,
                RuaOrigem = "Rua das Flores",
                NumeroOrigem = "120",
                BairroOrigem = "Jardins",
                CidadeOrigem = "Aracaju",
                CepOrigem = "49000000",
                RuaDestino = "Avenida Paulista",
                NumeroDestino = "1578",
                BairroDestino = "Centro",
                CidadeDestino = "Aracaju",
                CepDestino = "49000001",
                DescricaoItem = "Caixa com documentos",
                Peso = 2,
                Dimensoes = "Pequeno",
                ValorFrete = 15,
                Status = status,
                DataCriacao = new DateTime(2026, 11, 17)
            };
        }

        [TestMethod]
        [DataRow("P")]
        [DataRow("C")]
        public void ConfirmarGravaFreteDaRotaEPagamentoPendente(string metodo)
        {
            var solicitacao = NovaSolicitacao(0);
            var rota = new ResultadoRota(6.75m, 18);
            const decimal valorCotado = 14.13m;

            var id = serviceSolicitacaoEntrega.Confirmar(solicitacao, rota, valorCotado, metodo);

            context.ChangeTracker.Clear();
            var gravada = context.Solicitacaoentregas.Include(s => s.Pagamentos)
                .Single(s => s.Id == id);
            var pagamento = gravada.Pagamentos.Single();

            Assert.AreEqual(valorCotado, gravada.ValorFrete);
            Assert.AreEqual("PENDENTE", gravada.Status);
            Assert.AreEqual(valorCotado, pagamento.Valor);
            Assert.AreEqual(metodo, pagamento.Tipo);
            Assert.AreEqual("P", pagamento.Status);
            Assert.IsNull(pagamento.DataPagamento);
        }

        [TestMethod]
        public void ConfirmarRejeitaPrecoDiferenteDoCalculado()
        {
            var solicitacao = NovaSolicitacao(0);
            var rota = new ResultadoRota(6.75m, 18);

            Assert.ThrowsExactly<InvalidOperationException>(() =>
                serviceSolicitacaoEntrega.Confirmar(solicitacao, rota, 11.50m, "P"));

            Assert.IsFalse(context.Solicitacaoentregas.Any());
            Assert.IsFalse(context.Pagamentos.Any());
        }

        private void AdicionarEntregadorAprovado(uint id)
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
                Status = "A",
                Pessoa = pessoa
            });

            context.Pessoas.Add(pessoa);
            context.SaveChanges();
        }

        // ---------- GET ----------

        [TestMethod]
        public void Get_QuandoIdNaoExiste_DeveRetornarNulo()
        {
            // Arrange
            uint id = 999;

            // Act
            var solicitacao = serviceSolicitacaoEntrega.Get(id);

            // Assert
            Assert.IsNull(solicitacao);
        }

        [TestMethod]
        public void Get_QuandoIdExiste_DeveRetornarSolicitacaoCorrespondente()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(1));
            context.SaveChanges();

            // Act
            var solicitacao = serviceSolicitacaoEntrega.Get(1);

            // Assert
            Assert.IsNotNull(solicitacao);
            Assert.AreEqual(1u, solicitacao.Id);
            Assert.AreEqual("Caixa com documentos", solicitacao.DescricaoItem);
            Assert.AreEqual("PENDENTE", solicitacao.Status);
        }

        // ---------- CREATE ----------

        [TestMethod]
        public void Create_QuandoDadosSaoValidos_DeveRetornarIdDaSolicitacaoCriada()
        {
            // Arrange
            var solicitacao = NovaSolicitacao(2);

            // Act
            var idRetornado = serviceSolicitacaoEntrega.Create(solicitacao);

            // Assert
            Assert.AreEqual(2u, idRetornado);
        }

        [TestMethod]
        public void Create_QuandoDadosSaoValidos_DeveDefinirStatusPendenteEFreteCalculado()
        {
            // Arrange
            // Status, entregador e frete enviados devem ser ignorados pelo Service.
            var solicitacao = NovaSolicitacao(3, "CONCLUIDA");
            solicitacao.IdEntregador = 10;
            solicitacao.ValorFrete = 0;

            // Act
            serviceSolicitacaoEntrega.Create(solicitacao);

            // Limpa o rastreamento para consultar os dados salvos.
            context.ChangeTracker.Clear();

            // Assert
            var solicitacaoCriada = serviceSolicitacaoEntrega.Get(3);

            Assert.IsNotNull(solicitacaoCriada);
            Assert.AreEqual("PENDENTE", solicitacaoCriada.Status);
            Assert.IsNull(solicitacaoCriada.IdEntregador);
            Assert.AreEqual(15.00m, solicitacaoCriada.ValorFrete); // 10,00 + 2 kg x 2,50
            Assert.AreEqual(DateTime.Today, solicitacaoCriada.DataCriacao.Date);
        }

        [TestMethod]
        public void Create_QuandoPesoInvalido_DeveLancarExcecaoENaoArmazenar()
        {
            // Arrange
            var solicitacao = NovaSolicitacao(4);
            solicitacao.Peso = 0;

            // Act + Assert
            Assert.ThrowsExactly<ArgumentException>(
                () => serviceSolicitacaoEntrega.Create(solicitacao));

            Assert.AreEqual(0, context.Solicitacaoentregas.Count());
        }

        // ---------- EDIT ----------

        [TestMethod]
        public void Edit_QuandoSolicitacaoPendente_DeveAtualizarDadosERecalcularFrete()
        {
            // Arrange
            var solicitacao = NovaSolicitacao(5);

            context.Solicitacaoentregas.Add(solicitacao);
            context.SaveChanges();

            solicitacao.DescricaoItem = "Notebook";
            solicitacao.RuaDestino = "Rua Nova";
            solicitacao.Peso = 4;

            // Act
            serviceSolicitacaoEntrega.Edit(solicitacao);

            // Limpa o rastreamento para consultar os dados novamente.
            context.ChangeTracker.Clear();

            // Assert
            var solicitacaoAtualizada = serviceSolicitacaoEntrega.Get(5);

            Assert.IsNotNull(solicitacaoAtualizada);
            Assert.AreEqual("Notebook", solicitacaoAtualizada.DescricaoItem);
            Assert.AreEqual("Rua Nova", solicitacaoAtualizada.RuaDestino);
            Assert.AreEqual(20.00m, solicitacaoAtualizada.ValorFrete); // 10,00 + 4 kg x 2,50

            // Verifica se os demais dados foram preservados.
            Assert.AreEqual("PENDENTE", solicitacaoAtualizada.Status);
            Assert.AreEqual(1u, solicitacaoAtualizada.IdSolicitante);
        }

        [TestMethod]
        public void Edit_QuandoSolicitacaoNaoPendente_DeveLancarExcecaoENaoAlterar()
        {
            // Arrange
            var solicitacao = NovaSolicitacao(6, "EM_ANDAMENTO");

            context.Solicitacaoentregas.Add(solicitacao);
            context.SaveChanges();

            solicitacao.DescricaoItem = "Alteração não permitida";

            // Act + Assert
            Assert.ThrowsExactly<InvalidOperationException>(
                () => serviceSolicitacaoEntrega.Edit(solicitacao));

            // Limpa o rastreamento para consultar os dados salvos.
            context.ChangeTracker.Clear();

            var solicitacaoSalva = serviceSolicitacaoEntrega.Get(6);

            Assert.IsNotNull(solicitacaoSalva);
            Assert.AreEqual("Caixa com documentos", solicitacaoSalva.DescricaoItem);
        }

        // ---------- DELETE ----------

        [TestMethod]
        public void Delete_QuandoSolicitacaoPendente_DeveCancelarSemRemover()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(7));
            context.SaveChanges();

            // Act
            serviceSolicitacaoEntrega.Delete(7);

            // Assert
            var solicitacaoCancelada = serviceSolicitacaoEntrega.Get(7);

            Assert.IsNotNull(solicitacaoCancelada);
            Assert.AreEqual("CANCELADA", solicitacaoCancelada.Status);
            Assert.AreEqual(1, context.Solicitacaoentregas.Count());
        }

        [TestMethod]
        public void Delete_QuandoSolicitacaoNaoPendente_DeveLancarExcecaoENaoCancelar()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(8, "EM_ANDAMENTO"));
            context.SaveChanges();

            // Act + Assert
            Assert.ThrowsExactly<InvalidOperationException>(
                () => serviceSolicitacaoEntrega.Delete(8));

            var solicitacao = serviceSolicitacaoEntrega.Get(8);

            Assert.IsNotNull(solicitacao);
            Assert.AreEqual("EM_ANDAMENTO", solicitacao.Status);
        }

        [TestMethod]
        public void Delete_QuandoSolicitacaoNaoExiste_NaoDeveAlterarOsDados()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(9));
            context.SaveChanges();

            var quantidadeInicial = context.Solicitacaoentregas.Count();

            // Act
            serviceSolicitacaoEntrega.Delete(999);

            // Assert
            var quantidadeFinal = context.Solicitacaoentregas.Count();
            var solicitacaoExistente = serviceSolicitacaoEntrega.Get(9);

            Assert.AreEqual(quantidadeInicial, quantidadeFinal);
            Assert.IsNotNull(solicitacaoExistente);
            Assert.AreEqual("PENDENTE", solicitacaoExistente.Status);
        }



        [TestMethod]
        public void GetAll_QuandoExistemSolicitacoes_DeveRetornarTodasAsSolicitacoes()
        {
            // Arrange
            context.Solicitacaoentregas.AddRange(
                NovaSolicitacao(10),
                NovaSolicitacao(11, "CONCLUIDA"));
            context.SaveChanges();

            // Act
            var solicitacoes = serviceSolicitacaoEntrega.GetAll().ToList();

            // Assert
            Assert.IsNotNull(solicitacoes);
            Assert.HasCount(2, solicitacoes);

            CollectionAssert.AreEquivalent(
                new uint[] { 10, 11 },
                solicitacoes.Select(s => s.Id).ToList());
        }

        [TestMethod]
        public void GetAll_QuandoNaoHaSolicitacoes_DeveRetornarColecaoVazia()
        {
            // Arrange
            

            // Act
            var solicitacoes = serviceSolicitacaoEntrega.GetAll().ToList();

            // Assert
            Assert.IsNotNull(solicitacoes);
            Assert.IsEmpty(solicitacoes);
        }

    

        [TestMethod]
        [DataRow(1.0, 12.50)]
        [DataRow(2.0, 15.00)]
        [DataRow(10.0, 35.00)]
        public void CalculateShipping_QuandoPesoValido_DeveRetornarValorDoFrete(
            double peso, double freteEsperado)
        {
            // Act
            var frete = serviceSolicitacaoEntrega.CalculateShipping((decimal)peso);

            // Assert
            Assert.AreEqual((decimal)freteEsperado, frete);
        }

        [TestMethod]
        [DataRow(0.0)]
        [DataRow(-1.0)]
        public void CalculateShipping_QuandoPesoMenorOuIgualAZero_DeveLancarExcecao(double peso)
        {
            // Act + Assert
            Assert.ThrowsExactly<ArgumentException>(
                () => serviceSolicitacaoEntrega.CalculateShipping((decimal)peso));
        }

      
        // Ainda não implementados: dependem de novas colunas no banco de dados.

        [TestMethod]
        public void Assess_QuandoChamado_DeveLancarNotImplementedException()
        {
            // Act + Assert
            Assert.ThrowsExactly<NotImplementedException>(
                () => serviceSolicitacaoEntrega.Assess(1, 5, "Ótimo entregador"));
        }

        [TestMethod]
        public void ReportProblem_QuandoChamado_DeveLancarNotImplementedException()
        {
            // Act + Assert
            Assert.ThrowsExactly<NotImplementedException>(
                () => serviceSolicitacaoEntrega.ReportProblem(1, "Item danificado"));
        }

        [TestMethod]
        public void GetBySolicitante_DeveRetornarSomenteEntregasDoSolicitanteEmOrdemRecente()
        {
            // Arrange
            var antiga = NovaSolicitacao(60);
            antiga.IdSolicitante = 7;
            antiga.DataCriacao = new DateTime(2026, 11, 17);

            var recente = NovaSolicitacao(61, "EM_ANDAMENTO");
            recente.IdSolicitante = 7;
            recente.DataCriacao = new DateTime(2026, 11, 19);

            var deOutraPessoa = NovaSolicitacao(62);
            deOutraPessoa.IdSolicitante = 8;
            deOutraPessoa.DataCriacao = new DateTime(2026, 11, 20);

            context.Solicitacaoentregas.AddRange(antiga, recente, deOutraPessoa);
            context.SaveChanges();

            // Act
            var resultado = serviceSolicitacaoEntrega
                .GetBySolicitante(7)
                .ToList();

            // Assert
            Assert.HasCount(2, resultado);
            CollectionAssert.AreEqual(
                new uint[] { 61, 60 },
                resultado.Select(s => s.Id).ToArray());
        }

        [TestMethod]
        public void GetByIdAndSolicitante_DeveRetornarEntregaSomenteParaSeuSolicitante()
        {
            // Arrange
            var solicitacao = NovaSolicitacao(70);
            solicitacao.IdSolicitante = 7;

            context.Solicitacaoentregas.Add(solicitacao);
            context.SaveChanges();

            // Act
            var encontrada = serviceSolicitacaoEntrega
                .GetByIdAndSolicitante(70, 7);
            var deOutraPessoa = serviceSolicitacaoEntrega
                .GetByIdAndSolicitante(70, 8);
            var inexistente = serviceSolicitacaoEntrega
                .GetByIdAndSolicitante(999, 7);

            // Assert
            Assert.IsNotNull(encontrada);
            Assert.AreEqual(70u, encontrada.Id);
            Assert.IsNull(deOutraPessoa);
            Assert.IsNull(inexistente);
        }

        [TestMethod]
        public void GetPendingForDelivery_DeveRetornarSolicitacoesDisponiveisEmOrdem()
        {
            // Arrange
            AdicionarEntregadorAprovado(90);

            var primeira = NovaSolicitacao(81);
            primeira.DataCriacao = new DateTime(2026, 11, 17);

            var segunda = NovaSolicitacao(82);
            segunda.DataCriacao = new DateTime(2026, 11, 18);

            var atribuida = NovaSolicitacao(83);
            atribuida.IdEntregador = 91;

            var emAndamento = NovaSolicitacao(84, "EM_ANDAMENTO");

            context.Solicitacaoentregas.AddRange(
                primeira, segunda, atribuida, emAndamento);
            context.SaveChanges();

            // Act
            var resultado = serviceSolicitacaoEntrega
                .GetPendingForDelivery(90)
                .ToList();

            // Assert
            Assert.HasCount(2, resultado);
            CollectionAssert.AreEqual(
                new uint[] { 81, 82 },
                resultado.Select(s => s.Id).ToArray());
        }

        [TestMethod]
        public void AcceptDeliveryRequest_QuandoDadosSaoValidos_DeveAtribuirEntregadorEAtualizarStatus()
        {
            // Arrange
            AdicionarEntregadorAprovado(90);
            context.Solicitacaoentregas.Add(NovaSolicitacao(85));
            context.SaveChanges();

            // Act
            serviceSolicitacaoEntrega.AcceptDeliveryRequest(85, 90);
            context.ChangeTracker.Clear();

            // Assert
            var solicitacao = context.Solicitacaoentregas.Find(85u);

            Assert.IsNotNull(solicitacao);
            Assert.AreEqual(90u, solicitacao.IdEntregador);
            Assert.AreEqual("EM_ANDAMENTO", solicitacao.Status);
        }

        [TestMethod]
        public void GetPendingForDelivery_QuandoEntregadorNaoEstaAprovado_DeveLancarExcecao()
        {
            // Act / Assert
            Assert.ThrowsExactly<InvalidOperationException>(
                () => serviceSolicitacaoEntrega.GetPendingForDelivery(99));
        }

        [TestMethod]
        public void AcceptDeliveryRequest_QuandoSolicitacaoNaoExiste_DeveLancarExcecao()
        {
            // Arrange
            AdicionarEntregadorAprovado(90);

            // Act / Assert
            Assert.ThrowsExactly<KeyNotFoundException>(
                () => serviceSolicitacaoEntrega.AcceptDeliveryRequest(999, 90));
        }

        [TestMethod]
        public void AcceptDeliveryRequest_QuandoSolicitacaoJaFoiAtribuida_DeveLancarExcecao()
        {
            // Arrange
            AdicionarEntregadorAprovado(90);

            var solicitacao = NovaSolicitacao(86);
            solicitacao.IdEntregador = 91;

            context.Solicitacaoentregas.Add(solicitacao);
            context.SaveChanges();

            // Act / Assert
            Assert.ThrowsExactly<InvalidOperationException>(
                        () => serviceSolicitacaoEntrega.AcceptDeliveryRequest(86, 90));
                        }

                        // ==========================================
                        // TESTES PARA CalcularEntrega (NOVO)
                        // ==========================================

                        [TestMethod]
                        [DataRow(5.0, "pequeno", false, 11.50)] // 4 + (5 * 1.5) + 0
                        [DataRow(5.0, "Pequeno", false, 11.50)] // COM maiúscula
                        [DataRow(5.0, "medio", false, 14.50)] // 4 + (5 * 1.5) + 3
                        [DataRow(5.0, "Medio", false, 14.50)] // COM maiúscula
                        [DataRow(5.0, "médio", false, 14.50)] // COM acento
                        [DataRow(5.0, "grande", false, 17.50)] // 4 + (5 * 1.5) + 6
                        [DataRow(5.0, "Grande", false, 17.50)] // COM maiúscula
                        [DataRow(5.0, "extragrande", false, 20.50)] // 4 + (5 * 1.5) + 9
                        [DataRow(5.0, "ExtraGrande", false, 20.50)] // COM maiúscula
                        [DataRow(0.5, "pequeno", false, 7.00)] // Mínimo de R$ 7,00
                        [DataRow(2.0, "pequeno", true, 9.10)] // Com pico (30%): (4 + 3) * 1.3 = 9.1
                        public void CalcularEntrega_ComParametrosValidos_DeveRetornarValorCorreto(
                            double distancia, string tamanho, bool pico, double valorEsperado)
                        {
                            // Act
                            var resultado = serviceSolicitacaoEntrega.CalcularEntrega(
                                (decimal)distancia, 
                                tamanho, 
                                pico);

                            // Assert
                            Assert.AreEqual((decimal)valorEsperado, resultado.Total);
                            Assert.IsTrue(resultado.Aplicativo > 0, "Comissão do aplicativo deve ser maior que zero");
                            Assert.IsTrue(resultado.Entregador > 0, "Valor do entregador deve ser maior que zero");
                            Assert.AreEqual(resultado.Total, 
                                resultado.Aplicativo + resultado.Entregador, 
                                "Total deve ser a soma de aplicativo + entregador");
                        }

                        [TestMethod]
                        public void CalcularEntrega_ComDistanciaNegativa_DeveLancarException()
                        {
                            // Act + Assert
                            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                                () => serviceSolicitacaoEntrega.CalcularEntrega(-1m, "pequeno", false));
                        }

                        [TestMethod]
                        [DataRow("")]
                        [DataRow("   ")]
                        [DataRow("invalido")]
                        [DataRow("minusculo")]
                        public void CalcularEntrega_ComTamanhoInvalido_DeveLancarException(string tamanho)
                        {
                            // Act + Assert
                            Assert.ThrowsExactly<ArgumentException>(
                                () => serviceSolicitacaoEntrega.CalcularEntrega(5m, tamanho, false));
                        }

                        [TestMethod]
                        public void CalcularEntrega_ComecialComissaoDeve20Porcento()
                        {
                            // Arrange
                            decimal distancia = 10m;
                            decimal valorEsperado = 4m + (10m * 1.5m) + 0m; // 19
                            decimal comissaoEsperada = valorEsperado * 0.20m; // 3.8

                            // Act
                            var resultado = serviceSolicitacaoEntrega.CalcularEntrega(distancia, "pequeno", false);

                            // Assert
                            Assert.AreEqual(comissaoEsperada, resultado.Aplicativo);
                        }
                    }
                }
                () => serviceSolicitacaoEntrega.AcceptDeliveryRequest(86, 90));
        }

        // ---------- CANCELAR COM ESTORNO ----------

        // Cria um pagamento ligado a uma solicitação para os testes de estorno.
        private static Pagamento NovoPagamento(uint id, uint idSolicitacao, string status, decimal valor = 15)
        {
            return new Pagamento
            {
                Id = id,
                IdSolicitacaoEntrega = idSolicitacao,
                Valor = valor,
                Status = status,
                Tipo = "P",
                DataPagamento = status == "A" ? new DateTime(2026, 11, 17) : null
            };
        }

        [TestMethod]
        public void CancelWithRefund_QuandoPendenteComPagamentos_DeveCancelarEEstornarPendentesEAprovados()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(20));
            context.Pagamentos.Add(NovoPagamento(1, 20, "P"));
            context.Pagamentos.Add(NovoPagamento(2, 20, "A"));
            context.SaveChanges();

            // Act
            var quantidadeEstornada = serviceSolicitacaoEntrega.CancelWithRefund(20);
            context.ChangeTracker.Clear();

            // Assert
            Assert.AreEqual(2, quantidadeEstornada);
            Assert.AreEqual("CANCELADA", serviceSolicitacaoEntrega.Get(20)!.Status);

            var pagamentos = context.Pagamentos.Where(p => p.IdSolicitacaoEntrega == 20).ToList();

            Assert.IsTrue(pagamentos.All(p => p.Status == "E"));
            Assert.IsTrue(pagamentos.All(p => p.DataEstorno.HasValue));
            Assert.IsTrue(pagamentos.All(p => p.DataEstorno!.Value.Date == DateTime.Today));
        }

        [TestMethod]
        public void CancelWithRefund_QuandoPagamentoRecusadoOuEstornado_NaoDeveAlterarEsses()
        {
            // Arrange
            var dataEstornoAntiga = new DateTime(2026, 11, 1);

            context.Solicitacaoentregas.Add(NovaSolicitacao(21));
            context.Pagamentos.Add(NovoPagamento(3, 21, "R"));
            var jaEstornado = NovoPagamento(4, 21, "E");
            jaEstornado.DataEstorno = dataEstornoAntiga;
            context.Pagamentos.Add(jaEstornado);
            context.SaveChanges();

            // Act
            var quantidadeEstornada = serviceSolicitacaoEntrega.CancelWithRefund(21);
            context.ChangeTracker.Clear();

            // Assert
            Assert.AreEqual(0, quantidadeEstornada);
            Assert.AreEqual("CANCELADA", serviceSolicitacaoEntrega.Get(21)!.Status);

            var recusado = context.Pagamentos.Find(3u)!;
            var estornado = context.Pagamentos.Find(4u)!;

            Assert.AreEqual("R", recusado.Status);
            Assert.IsNull(recusado.DataEstorno);
            Assert.AreEqual("E", estornado.Status);
            Assert.AreEqual(dataEstornoAntiga, estornado.DataEstorno);
        }

        [TestMethod]
        public void CancelWithRefund_QuandoExistemPagamentosDeOutraSolicitacao_NaoDeveEstornarEsses()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(22));
            context.Solicitacaoentregas.Add(NovaSolicitacao(23));
            context.Pagamentos.Add(NovoPagamento(5, 22, "A"));
            context.Pagamentos.Add(NovoPagamento(6, 23, "A"));
            context.SaveChanges();

            // Act
            serviceSolicitacaoEntrega.CancelWithRefund(22);
            context.ChangeTracker.Clear();

            // Assert
            Assert.AreEqual("E", context.Pagamentos.Find(5u)!.Status);
            Assert.AreEqual("A", context.Pagamentos.Find(6u)!.Status);
            Assert.AreEqual("PENDENTE", serviceSolicitacaoEntrega.Get(23)!.Status);
        }

        [TestMethod]
        public void CancelWithRefund_QuandoSemPagamentos_DeveCancelarERetornarZero()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(24));
            context.SaveChanges();

            // Act
            var quantidadeEstornada = serviceSolicitacaoEntrega.CancelWithRefund(24);

            // Assert
            Assert.AreEqual(0, quantidadeEstornada);
            Assert.AreEqual("CANCELADA", serviceSolicitacaoEntrega.Get(24)!.Status);
        }

        [TestMethod]
        public void CancelWithRefund_QuandoSolicitacaoNaoPendente_DeveLancarExcecaoENaoEstornar()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(25, "EM_ANDAMENTO"));
            context.Pagamentos.Add(NovoPagamento(7, 25, "A"));
            context.SaveChanges();

            // Act + Assert
            Assert.ThrowsExactly<InvalidOperationException>(
                () => serviceSolicitacaoEntrega.CancelWithRefund(25));

            context.ChangeTracker.Clear();

            Assert.AreEqual("EM_ANDAMENTO", serviceSolicitacaoEntrega.Get(25)!.Status);

            var pagamento = context.Pagamentos.Find(7u)!;

            Assert.AreEqual("A", pagamento.Status);
            Assert.IsNull(pagamento.DataEstorno);
        }

        [TestMethod]
        public void CancelWithRefund_QuandoSolicitacaoNaoExiste_DeveLancarKeyNotFoundException()
        {
            // Act + Assert
            Assert.ThrowsExactly<KeyNotFoundException>(
                () => serviceSolicitacaoEntrega.CancelWithRefund(999));
        }

        [TestMethod]
        public void GetRefundablePayments_QuandoChamado_DeveRetornarSomentePendentesEAprovadosDaSolicitacao()
        {
            // Arrange
            context.Solicitacaoentregas.Add(NovaSolicitacao(26));
            context.Solicitacaoentregas.Add(NovaSolicitacao(27));
            context.Pagamentos.Add(NovoPagamento(8, 26, "P", 10));
            context.Pagamentos.Add(NovoPagamento(9, 26, "A", 20));
            context.Pagamentos.Add(NovoPagamento(10, 26, "R", 30));
            context.Pagamentos.Add(NovoPagamento(11, 26, "E", 40));
            context.Pagamentos.Add(NovoPagamento(12, 27, "A", 50));
            context.SaveChanges();

            // Act
            var pagamentos = serviceSolicitacaoEntrega.GetRefundablePayments(26).ToList();

            // Assert
            Assert.AreEqual(2, pagamentos.Count);
            Assert.AreEqual(30m, pagamentos.Sum(p => p.Valor));
            Assert.IsTrue(pagamentos.All(p => p.IdSolicitacaoEntrega == 26));
        }
    }
}
