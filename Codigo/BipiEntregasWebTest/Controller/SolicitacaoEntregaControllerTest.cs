using System.Diagnostics.CodeAnalysis;
using AutoMapper;
using BipiEntregasWeb.Controllers;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;
using System.Text.Json;

namespace BipiEntregasWeb.Controllers.Tests;

[TestClass]
public class SolicitacaoEntregaControllerTests
{
    private Mock<ISolicitacaoEntregaService> serviceMock = null!;
    private Mock<IMapper> mapperMock = null!;
    private SolicitacaoEntregaController controller = null!;
    private SessaoDeTeste sessao = null!;

    [TestInitialize]
    public void Inicializar()
    {
        serviceMock = new Mock<ISolicitacaoEntregaService>();
        mapperMock = new Mock<IMapper>();
        sessao = new SessaoDeTeste();

        mapperMock
            .Setup(mapper => mapper.Map<List<SolicitacaoEntregaViewModel>>(
                It.IsAny<object>()))
            .Returns((object origem) =>
                ((IEnumerable<Solicitacaoentrega>)origem)
                .Select(s => new SolicitacaoEntregaViewModel
                {
                    Id = s.Id,
                    Status = s.Status
                })
                .ToList());

        controller = new SolicitacaoEntregaController(
            serviceMock.Object,
            mapperMock.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                Session = sessao
            }
        };
    }

    [TestMethod]
    public async Task ConfirmacaoRejeitaAlteracaoDaRotaEGravaUmaVezPorCotacao()
    {
        AutenticarSolicitante();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var dados = new ConfirmacaoEntregaViewModel
        {
            RuaOrigem = "Rua das Flores", NumeroOrigem = "120", BairroOrigem = "Centro",
            CidadeOrigem = "Aracaju", CepOrigem = "49000000",
            RuaDestino = "Rua da Praia", NumeroDestino = "50", BairroDestino = "Praia",
            CidadeDestino = "Aracaju", CepDestino = "49000001",
            TamanhoAproximado = "Pequeno", DescricaoItem = "Caixa",
            FaixaPeso = "1a5", MetodoPagamento = "P"
        };
        var rota = new ResultadoRota(6.75m, 18);
        var roteamento = new Mock<IRoteamentoService>();
        roteamento.Setup(r => r.CalcularRotaAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(rota);
        var cotacao = CriarControllerCotacao(roteamento);
        serviceMock.Setup(s => s.CalcularEntrega(rota.DistanciaKm, "Pequeno", false))
            .Returns((14.13m, 2.83m, 11.30m));
        serviceMock.Setup(s => s.Confirmar(It.IsAny<Solicitacaoentrega>(), rota, 14.13m, "P"))
            .Returns(42u);
        controller.Url = Mock.Of<IUrlHelper>();

        var resposta = await cotacao.Calcular(dados.DadosCotados(), cache, CancellationToken.None);
        var json = Assert.IsInstanceOfType<JsonResult>(resposta);
        var codigo = JsonSerializer.SerializeToElement(json.Value).GetProperty("codigo").GetGuid();
        var confirmacao = dados with { CodigoCotacao = codigo };

        Assert.IsInstanceOfType<ConflictObjectResult>(
            controller.Create(confirmacao with { NumeroOrigem = "121" }, cache));
        Assert.IsInstanceOfType<ConflictObjectResult>(
            controller.Create(confirmacao with { CodigoCotacao = Guid.NewGuid() }, cache));
        Assert.IsInstanceOfType<JsonResult>(controller.Create(confirmacao, cache));
        Assert.IsInstanceOfType<JsonResult>(controller.Create(confirmacao, cache));

        serviceMock.Verify(s => s.Confirmar(It.Is<Solicitacaoentrega>(e =>
            e.IdSolicitante == 7 && e.NumeroOrigem == "120" && e.Dimensoes == "Pequeno"),
            rota, 14.13m, "P"), Times.Once);
        serviceMock.Verify(s => s.Confirmar(It.IsAny<Solicitacaoentrega>(),
            It.IsAny<ResultadoRota>(), It.IsAny<decimal>(), It.IsAny<string>()), Times.Once);
    }

    [TestMethod]
    public async Task CotacaoSemRotaRetorna503SemCalcularFrete()
    {
        AutenticarSolicitante();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var roteamento = new Mock<IRoteamentoService>();
        roteamento.Setup(r => r.CalcularRotaAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException());

        var resultado = await CriarControllerCotacao(roteamento).Calcular(
            new CotacaoEntregaViewModel { TamanhoAproximado = "Pequeno" },
            cache, CancellationToken.None);

        Assert.AreEqual(503, Assert.IsInstanceOfType<ObjectResult>(resultado).StatusCode);
        serviceMock.Verify(s => s.CalcularEntrega(It.IsAny<decimal>(), It.IsAny<string>(),
            It.IsAny<bool>()), Times.Never);
    }

    private CotacaoEntregaController CriarControllerCotacao(Mock<IRoteamentoService> roteamento) =>
        new(roteamento.Object, serviceMock.Object, NullLogger<CotacaoEntregaController>.Instance)
        {
            ControllerContext = controller.ControllerContext
        };

    private void AutenticarSolicitante()
    {
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "S");
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, "7") }, "Teste"));
    }

    [TestMethod]
    public void Acompanhar_QuandoNaoEstaLogado_DeveRedirecionarParaLogin()
    {
        // Act
        var resultado = controller.Acompanhar();

        // Assert
        var redirect = Assert.IsInstanceOfType<RedirectToActionResult>(resultado);
        Assert.AreEqual("Login", redirect.ActionName);
        Assert.AreEqual("Pessoa", redirect.ControllerName);

        serviceMock.Verify(
            service => service.GetBySolicitante(It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void Acompanhar_QuandoPerfilAtivoNaoEhSolicitante_DeveRetornar403()
    {
        // Arrange
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "E");

        // Act
        var resultado = controller.Acompanhar();

        // Assert
        var status = Assert.IsInstanceOfType<StatusCodeResult>(resultado);
        Assert.AreEqual(403, status.StatusCode);

        serviceMock.Verify(
            service => service.GetBySolicitante(It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void Acompanhar_QuandoSolicitanteEstaLogado_DeveExibirSuasEntregas()
    {
        // Arrange
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "S");

        serviceMock
            .Setup(service => service.GetBySolicitante(7))
            .Returns(new[]
            {
                new Solicitacaoentrega
                {
                    Id = 20,
                    IdSolicitante = 7,
                    Status = "PENDENTE"
                }
            });

        // Act
        var resultado = controller.Acompanhar();

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        Assert.AreEqual(
            "~/Views/AcompanharEntrega/Acompanhar.cshtml",
            view.ViewName);

        var entregas =
            Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(
                view.Model);

        Assert.HasCount(1, entregas);
        Assert.AreEqual(20u, entregas[0].Id);
        Assert.AreEqual("PENDENTE", entregas[0].Status);

        serviceMock.Verify(
            service => service.GetBySolicitante(7),
            Times.Once);
    }

    [TestMethod]
    public void Acompanhar_SemFiltro_DeveExibirTodasAsEntregasEIndicadores()
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar();

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(4, entregas);
        Assert.AreEqual(4, view.ViewData["TotalPedidos"]);
        Assert.AreEqual(1, view.ViewData["TotalEmRota"]);
        Assert.AreEqual(1, view.ViewData["TotalEntregues"]);
        Assert.IsNull(view.ViewData["StatusFiltro"]);
        Assert.IsNull(view.ViewData["Busca"]);
    }

    [TestMethod]
    public void Acompanhar_ComFiltroDeStatus_DeveExibirApenasEntregasDoStatus()
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar(status: "concluida");

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(1, entregas);
        Assert.AreEqual(12u, entregas[0].Id);
        Assert.AreEqual("CONCLUIDA", view.ViewData["StatusFiltro"]);

        // Os indicadores continuam considerando todos os pedidos.
        Assert.AreEqual(4, view.ViewData["TotalPedidos"]);
    }

    [TestMethod]
    public void Acompanhar_ComStatusInvalido_DeveIgnorarFiltro()
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar(status: "QUALQUER");

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(4, entregas);
        Assert.IsNull(view.ViewData["StatusFiltro"]);
    }

    [TestMethod]
    [DataRow("BIP-11")]
    [DataRow("bip11")]
    [DataRow("11")]
    public void Acompanhar_ComBuscaPorCodigo_DeveExibirEntregaCorrespondente(string busca)
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar(busca: busca);

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(1, entregas);
        Assert.AreEqual(11u, entregas[0].Id);
    }

    [TestMethod]
    public void Acompanhar_ComBuscaPorCidade_DeveIgnorarMaiusculasEMinusculas()
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar(busca: "  itabaiana ");

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(2, entregas);
        CollectionAssert.AreEquivalent(
            new[] { 11u, 13u },
            entregas.Select(e => e.Id).ToList());
        Assert.AreEqual("itabaiana", view.ViewData["Busca"]);
    }

    [TestMethod]
    public void Acompanhar_ComStatusEBusca_DeveAplicarOsDoisFiltros()
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar(status: "CANCELADA", busca: "Itabaiana");

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(1, entregas);
        Assert.AreEqual(13u, entregas[0].Id);
    }

    [TestMethod]
    public void Acompanhar_ComBuscaSemResultado_DeveRetornarListaVazia()
    {
        // Arrange
        ConfigurarEntregasParaFiltro();

        // Act
        var resultado = controller.Acompanhar(busca: "BIP-999");

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var entregas = Assert.IsInstanceOfType<List<SolicitacaoEntregaViewModel>>(view.Model);

        Assert.HasCount(0, entregas);
        Assert.AreEqual(4, view.ViewData["TotalPedidos"]);
    }

    // Entregas do solicitante 7 usadas nos testes do filtro.
    private void ConfigurarEntregasParaFiltro()
    {
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "S");

        serviceMock
            .Setup(service => service.GetBySolicitante(7))
            .Returns(new[]
            {
                new Solicitacaoentrega { Id = 10, IdSolicitante = 7, Status = "PENDENTE", CidadeDestino = "Aracaju" },
                new Solicitacaoentrega { Id = 11, IdSolicitante = 7, Status = "EM_ANDAMENTO", CidadeDestino = "Itabaiana" },
                new Solicitacaoentrega { Id = 12, IdSolicitante = 7, Status = "CONCLUIDA", CidadeDestino = "Lagarto" },
                new Solicitacaoentrega { Id = 13, IdSolicitante = 7, Status = "CANCELADA", CidadeDestino = "Itabaiana" }
            });
    }

    [TestMethod]
    public void AcompanharDetalhes_QuandoNaoEstaLogado_DeveRedirecionarParaLogin()
    {
        // Act
        var resultado = controller.AcompanharDetalhes(20);

        // Assert
        var redirect = Assert.IsInstanceOfType<RedirectToActionResult>(resultado);
        Assert.AreEqual("Login", redirect.ActionName);
        Assert.AreEqual("Pessoa", redirect.ControllerName);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(
                It.IsAny<uint>(), It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void AcompanharDetalhes_QuandoPerfilAtivoNaoEhSolicitante_DeveRetornar403()
    {
        // Arrange
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "E");

        // Act
        var resultado = controller.AcompanharDetalhes(20);

        // Assert
        var status = Assert.IsInstanceOfType<StatusCodeResult>(resultado);
        Assert.AreEqual(403, status.StatusCode);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(
                It.IsAny<uint>(), It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void AcompanharDetalhes_QuandoIdEhZero_DeveRetornarBadRequest()
    {
        // Arrange
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "S");

        // Act
        var resultado = controller.AcompanharDetalhes(0);

        // Assert
        Assert.IsInstanceOfType<BadRequestResult>(resultado);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(
                It.IsAny<uint>(), It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void AcompanharDetalhes_QuandoEntregaPertenceAoSolicitante_DeveExibirDetalhes()
    {
        // Arrange
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "S");

        var solicitacao = new Solicitacaoentrega
        {
            Id = 20,
            IdSolicitante = 7,
            Status = "EM_ANDAMENTO"
        };

        serviceMock
            .Setup(service => service.GetByIdAndSolicitante(20, 7))
            .Returns(solicitacao);

        mapperMock
            .Setup(mapper => mapper.Map<SolicitacaoEntregaViewModel>(
                It.IsAny<object>()))
            .Returns((object origem) =>
            {
                var entrega = (Solicitacaoentrega)origem;
                return new SolicitacaoEntregaViewModel
                {
                    Id = entrega.Id,
                    Status = entrega.Status
                };
            });

        // Act
        var resultado = controller.AcompanharDetalhes(20);

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        Assert.AreEqual(
            "~/Views/AcompanharEntrega/AcompanharDetalhes.cshtml",
            view.ViewName);

        var model = Assert.IsInstanceOfType<SolicitacaoEntregaViewModel>(
            view.Model);
        Assert.AreEqual(20u, model.Id);
        Assert.AreEqual("EM_ANDAMENTO", model.Status);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(20, 7),
            Times.Once);
    }

    [TestMethod]
    public void AcompanharDetalhes_QuandoEntregaNaoPertenceAoSolicitante_DeveRetornarNotFound()
    {
        // Arrange
        sessao.SetInt32("IdPessoa", 7);
        sessao.SetString("PerfilAtivo", "S");

        serviceMock
            .Setup(service => service.GetByIdAndSolicitante(20, 7))
            .Returns((Solicitacaoentrega?)null);

        // Act
        var resultado = controller.AcompanharDetalhes(20);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(20, 7),
            Times.Once);
    }

    [TestMethod]
    public void Create_SemIdRepetir_DeveAbrirFormularioVazio()
    {
        // Arrange
        AutenticarSolicitante();

        // Act
        var resultado = controller.Create();

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<SolicitacaoEntregaViewModel>(view.Model);

        Assert.AreEqual(string.Empty, model.RuaOrigem);
        Assert.AreEqual(string.Empty, model.DescricaoItem);
        Assert.IsNull(view.ViewData["IdRepetido"]);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(It.IsAny<uint>(), It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void Create_ComIdRepetirDoSolicitante_DevePreencherEnderecosEItem()
    {
        // Arrange
        AutenticarSolicitante();

        serviceMock
            .Setup(service => service.GetByIdAndSolicitante(20, 7))
            .Returns(new Solicitacaoentrega
            {
                Id = 20,
                IdSolicitante = 7,
                Status = "CONCLUIDA",
                ValorFrete = 14.13m,
                RuaOrigem = "Rua das Flores", NumeroOrigem = "120", BairroOrigem = "Centro",
                CidadeOrigem = "Aracaju", CepOrigem = "49000000",
                RuaDestino = "Rua da Praia", NumeroDestino = "50", BairroDestino = "Atalaia",
                CidadeDestino = "Aracaju", CepDestino = "49035000",
                DescricaoItem = "Caixa com documentos"
            });

        // Act
        var resultado = controller.Create(idRepetir: 20);

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<SolicitacaoEntregaViewModel>(view.Model);

        Assert.AreEqual("Rua das Flores", model.RuaOrigem);
        Assert.AreEqual("120", model.NumeroOrigem);
        Assert.AreEqual("Centro", model.BairroOrigem);
        Assert.AreEqual("Aracaju", model.CidadeOrigem);
        Assert.AreEqual("49000000", model.CepOrigem);
        Assert.AreEqual("Rua da Praia", model.RuaDestino);
        Assert.AreEqual("50", model.NumeroDestino);
        Assert.AreEqual("Atalaia", model.BairroDestino);
        Assert.AreEqual("Aracaju", model.CidadeDestino);
        Assert.AreEqual("49035000", model.CepDestino);
        Assert.AreEqual("Caixa com documentos", model.DescricaoItem);

        // Código, status e frete da entrega anterior não são copiados.
        Assert.AreEqual(0u, model.Id);
        Assert.AreEqual(string.Empty, model.Status);
        Assert.AreEqual(0m, model.ValorFrete);
        Assert.AreEqual(20u, view.ViewData["IdRepetido"]);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(20, 7),
            Times.Once);
    }

    [TestMethod]
    public void Create_ComIdRepetirDeOutroSolicitanteOuInexistente_DeveAbrirFormularioVazio()
    {
        // Arrange
        AutenticarSolicitante();

        // O Service retorna null quando a entrega não pertence ao solicitante.
        serviceMock
            .Setup(service => service.GetByIdAndSolicitante(99, 7))
            .Returns((Solicitacaoentrega?)null);

        // Act
        var resultado = controller.Create(idRepetir: 99);

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<SolicitacaoEntregaViewModel>(view.Model);

        Assert.AreEqual(string.Empty, model.RuaOrigem);
        Assert.AreEqual(string.Empty, model.DescricaoItem);
        Assert.IsNull(view.ViewData["IdRepetido"]);
    }

    [TestMethod]
    public void Create_ComIdRepetirZero_NaoDeveConsultarEntrega()
    {
        // Arrange
        AutenticarSolicitante();

        // Act
        var resultado = controller.Create(idRepetir: 0);

        // Assert
        Assert.IsInstanceOfType<ViewResult>(resultado);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(It.IsAny<uint>(), It.IsAny<uint>()),
            Times.Never);
    }

    [TestMethod]
    public void Create_ComIdRepetirSemEstarLogado_DeveRedirecionarParaLogin()
    {
        // Act
        var resultado = controller.Create(idRepetir: 20);

        // Assert
        var redirect = Assert.IsInstanceOfType<RedirectToActionResult>(resultado);
        Assert.AreEqual("Login", redirect.ActionName);

        serviceMock.Verify(
            service => service.GetByIdAndSolicitante(It.IsAny<uint>(), It.IsAny<uint>()),
            Times.Never);
    }

    private sealed class SessaoDeTeste : ISession
    {
        private readonly Dictionary<string, byte[]> valores = new();

        public bool IsAvailable => true;
        public string Id => "sessao-de-teste";
        public IEnumerable<string> Keys => valores.Keys;

        public void Clear() => valores.Clear();

        public Task CommitAsync(
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task LoadAsync(
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Remove(string key) => valores.Remove(key);

        public void Set(string key, byte[] value) => valores[key] = value;

        public bool TryGetValue(
            string key,
            [NotNullWhen(true)] out byte[]? value)
            => valores.TryGetValue(key, out value);
    }
}
