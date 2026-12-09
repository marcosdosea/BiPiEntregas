using BipiEntregasWeb.Controllers;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace BipiEntregasWeb.Controllers.Tests;

[TestClass]
public class AdministradorControllerTests
{
    private Mock<IPessoaService> pessoaServiceMock = null!;
    private AdministradorController controller = null!;

    [TestInitialize]
    public void Inicializar()
    {
        pessoaServiceMock = new Mock<IPessoaService>();
        controller = new AdministradorController(pessoaServiceMock.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        controller.TempData = new TempDataDictionary(
            controller.ControllerContext.HttpContext,
            Mock.Of<ITempDataProvider>());
    }

    [TestMethod]
    public void Arquivo_QuandoExiste_DeveForcarDownload()
    {
        pessoaServiceMock.Setup(s => s.ObterArquivo(42, "veiculo")).Returns("%PDF-"u8.ToArray());
        var arquivo = Assert.IsInstanceOfType<FileContentResult>(controller.Arquivo(42, "veiculo"));
        Assert.AreEqual("application/octet-stream", arquivo.ContentType);
        Assert.AreEqual("documento-42.pdf", arquivo.FileDownloadName);
        Assert.AreEqual("nosniff", controller.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.IsInstanceOfType<NotFoundResult>(controller.Arquivo(42, "residencia"));
    }

    [TestMethod]
    public void AlterarStatus_ExibeBloqueioDoUltimoAdministrador()
    {
        pessoaServiceMock.Setup(s => s.AlterarStatus(42, false)).Returns(AlteracaoStatusPessoa.UltimoAdministrador);
        var resultado = Assert.IsInstanceOfType<RedirectToActionResult>(controller.AlterarStatus(42, false));
        Assert.AreEqual(nameof(AdministradorController.Pessoas), resultado.ActionName);
        Assert.AreEqual("O último administrador ativo não pode ser desativado.", controller.TempData["Erro"]);
        Assert.IsInstanceOfType<BadRequestResult>(controller.AlterarStatus(42, null));
    }

    [TestMethod]
    public void CadastrosPendentes_QuandoHaCadastros_DeveExibirLista()
    {
        // Arrange
        var pessoa = new Pessoa
        {
            Id = 42,
            Nome = "Entregador Pendente",
            Cpf = "12345678901",
            Email = "entregador@example.com",
            Cnh = "CNH-123",
            Veiculo = "Moto",
            Placa = "ABC1234",
            DocumentoVeiculo = [1, 2, 3]
        };

        pessoaServiceMock
            .Setup(service => service.GetPendingDeliveryRegistrations())
            .Returns(new[] { pessoa });

        // Act
        var resultado = controller.CadastrosPendentes();

        // Assert
        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var cadastros =
            Assert.IsInstanceOfType<List<CadastrosPendentesViewModel>>(
                view.ViewData.Model);

        Assert.HasCount(1, cadastros);
        Assert.AreEqual(42u, cadastros[0].Id);
        Assert.AreEqual("Entregador Pendente", cadastros[0].Nome);
        Assert.IsTrue(cadastros[0].PossuiDocumentoVeiculo);

        pessoaServiceMock.Verify(
            service => service.GetPendingDeliveryRegistrations(),
            Times.Once);
    }

    [TestMethod]
    public void Aprovar_QuandoServicoAprova_DeveExibirSucessoERedirecionar()
    {
        // Act
        var resultado = controller.Aprovar(42);

        // Assert
        VerificarRedirecionamento(resultado);
        Assert.AreEqual("Cadastro aprovado.", controller.TempData["Sucesso"]);

        pessoaServiceMock.Verify(
            service => service.ApproveRegistration(42),
            Times.Once);
    }

    [TestMethod]
    public void Aprovar_QuandoCadastroNaoExiste_DeveExibirErro()
        {
            // Arrange
            pessoaServiceMock
                .Setup(service => service.ApproveRegistration(999))
                .Throws(new KeyNotFoundException(
                    "Cadastro não encontrado."));

            // Act
            var resultado = controller.Aprovar(999);

            // Assert
            VerificarRedirecionamento(resultado);

            Assert.AreEqual(
                "Cadastro não encontrado.",
                controller.TempData["Erro"]);

            pessoaServiceMock.Verify(
                service => service.ApproveRegistration(999),
                Times.Once);
        }

    [TestMethod]
    public void Rejeitar_QuandoMotivoValido_DeveExibirSucessoERedirecionar()
    {
        // Arrange
        var modelo = new RejeitarCadastroViewModel
        {
            Motivo = "Documento ilegível"
        };

        // Act
        var resultado = controller.Rejeitar(42, modelo);

        // Assert
        VerificarRedirecionamento(resultado);
        Assert.AreEqual("Cadastro rejeitado.", controller.TempData["Sucesso"]);

        pessoaServiceMock.Verify(
            service => service.RejectRegistration(42, "Documento ilegível"),
            Times.Once);
    }

    [TestMethod]
    public void Rejeitar_QuandoModelStateInvalido_NaoDeveChamarServico()
    {
        // Arrange
        controller.ModelState.AddModelError("Motivo", "Informe o motivo.");

        var modelo = new RejeitarCadastroViewModel();

        // Act
        var resultado = controller.Rejeitar(42, modelo);

        // Assert
        VerificarRedirecionamento(resultado);
        Assert.AreEqual(
            "Informe um motivo válido para a rejeição.",
            controller.TempData["Erro"]);

        pessoaServiceMock.Verify(
            service => service.RejectRegistration(
                It.IsAny<uint>(),
                It.IsAny<string>()),
            Times.Never);
    }

    private static void VerificarRedirecionamento(IActionResult resultado)
    {
        var redirect =
            Assert.IsInstanceOfType<RedirectToActionResult>(resultado);

        Assert.AreEqual("CadastrosPendentes", redirect.ActionName);
    }
}