using System.Diagnostics.CodeAnalysis;
using AutoMapper;
using BipiEntregasWeb.Controllers;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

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