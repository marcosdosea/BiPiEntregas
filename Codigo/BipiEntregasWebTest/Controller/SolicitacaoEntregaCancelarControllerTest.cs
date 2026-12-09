using AutoMapper;
using Core;
using Core.Service;
using BipiEntregasWeb.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace BipiEntregasWeb.Controllers.Tests;

// Testes do Cancelar com Estorno no SolicitacaoEntregaController.
[TestClass]
public class SolicitacaoEntregaCancelarControllerTests
{
    private Mock<ISolicitacaoEntregaService> solicitacaoEntregaServiceMock = null!;
    private Mock<IMapper> mapperMock = null!;
    private SolicitacaoEntregaController controller = null!;

    [TestInitialize]
    public void Inicializar()
    {
        solicitacaoEntregaServiceMock = new Mock<ISolicitacaoEntregaService>();
        mapperMock = new Mock<IMapper>();

        solicitacaoEntregaServiceMock
            .Setup(service => service.Get(1))
            .Returns(ObterSolicitacao(1, "PENDENTE"));

        solicitacaoEntregaServiceMock
            .Setup(service => service.Get(2))
            .Returns(ObterSolicitacao(2, "EM_ANDAMENTO"));

        solicitacaoEntregaServiceMock
            .Setup(service => service.Get(999))
            .Returns((Solicitacaoentrega?)null);

        solicitacaoEntregaServiceMock
            .Setup(service => service.GetRefundablePayments(1))
            .Returns(new List<Pagamento>
            {
                new() { Id = 1, IdSolicitacaoEntrega = 1, Valor = 15, Status = "P", Tipo = "P" },
                new() { Id = 2, IdSolicitacaoEntrega = 1, Valor = 10, Status = "A", Tipo = "C" }
            });

        solicitacaoEntregaServiceMock
            .Setup(service => service.GetRefundablePayments(2))
            .Returns(new List<Pagamento>());

        mapperMock
            .Setup(mapper => mapper.Map<SolicitacaoEntregaViewModel>(It.IsAny<object>()))
            .Returns((object origem) =>
            {
                var solicitacao = (Solicitacaoentrega)origem;

                return new SolicitacaoEntregaViewModel
                {
                    Id = solicitacao.Id,
                    Status = solicitacao.Status,
                    DescricaoItem = solicitacao.DescricaoItem,
                    ValorFrete = solicitacao.ValorFrete
                };
            });

        controller = new SolicitacaoEntregaController(
            solicitacaoEntregaServiceMock.Object,
            mapperMock.Object)
        {
            TempData = new TempDataDictionary(
                new DefaultHttpContext(),
                Mock.Of<ITempDataProvider>())
        };
    }

    [TestMethod]
    public void Cancelar_Get_QuandoSolicitacaoExiste_DeveMostrarResumoDoEstorno()
    {
        // Act
        var resultado = controller.Cancelar(1);

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<CancelarSolicitacaoViewModel>(viewResult.ViewData.Model);

        Assert.AreEqual(1u, model.Solicitacao.Id);
        Assert.AreEqual(2, model.QuantidadePagamentosEstorno);
        Assert.AreEqual(25m, model.ValorEstorno);
    }

    [TestMethod]
    public void Cancelar_Get_QuandoSolicitacaoNaoExiste_DeveRetornarNotFound()
    {
        // Act
        var resultado = controller.Cancelar(999);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);
    }

    [TestMethod]
    public void Cancelar_Post_QuandoPendente_DeveCancelarERedirecionarParaIndex()
    {
        // Arrange
        solicitacaoEntregaServiceMock
            .Setup(service => service.CancelWithRefund(1))
            .Returns(2);

        // Act
        var resultado = controller.Cancelar(1, new FormCollection(new()));

        // Assert
        var redirect = Assert.IsInstanceOfType<RedirectToActionResult>(resultado);

        Assert.AreEqual("Index", redirect.ActionName);
        solicitacaoEntregaServiceMock.Verify(service => service.CancelWithRefund(1), Times.Once);
        StringAssert.Contains(controller.TempData["Sucesso"] as string, "2 pagamento(s) estornado(s)");
    }

    [TestMethod]
    public void Cancelar_Post_QuandoNaoPendente_DeveVoltarParaViewComErro()
    {
        // Arrange
        solicitacaoEntregaServiceMock
            .Setup(service => service.CancelWithRefund(2))
            .Throws(new InvalidOperationException(
                "Só é possível cancelar solicitações aguardando entregador."));

        // Act
        var resultado = controller.Cancelar(2, new FormCollection(new()));

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        Assert.IsInstanceOfType<CancelarSolicitacaoViewModel>(viewResult.ViewData.Model);
        Assert.IsFalse(controller.ModelState.IsValid);
    }

    [TestMethod]
    public void Cancelar_Post_QuandoSolicitacaoNaoExiste_DeveRetornarNotFoundSemCancelar()
    {
        // Act
        var resultado = controller.Cancelar(999, new FormCollection(new()));

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);
        solicitacaoEntregaServiceMock.Verify(
            service => service.CancelWithRefund(It.IsAny<uint>()), Times.Never);
    }

    private static Solicitacaoentrega ObterSolicitacao(uint id, string status)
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
            CidadeDestino = "Itabaiana",
            CepDestino = "49500000",
            DescricaoItem = "Caixa com documentos",
            Peso = 2,
            Dimensoes = "Pequeno",
            ValorFrete = 15,
            Status = status,
            DataCriacao = new DateTime(2026, 11, 17)
        };
    }
}
