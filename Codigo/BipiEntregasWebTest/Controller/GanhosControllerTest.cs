using System.Diagnostics.CodeAnalysis;
using AutoMapper;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace BipiEntregasWeb.Controllers.Tests;

// Testes do Consultar ganhos no GanhosController.
[TestClass]
public class GanhosControllerTests
{
    private const int ID_ENTREGADOR = 10;

    private Mock<IGanhosService> ganhosServiceMock = null!;
    private Mock<IMapper> mapperMock = null!;
    private SessaoDeTeste sessao = null!;
    private GanhosController controller = null!;

    [TestInitialize]
    public void Inicializar()
    {
        ganhosServiceMock = new Mock<IGanhosService>();
        mapperMock = new Mock<IMapper>();
        sessao = new SessaoDeTeste();

        ganhosServiceMock
            .Setup(s => s.ConsultarGanhos(ID_ENTREGADOR, It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
            .Returns(new ResumoGanhos
            {
                Entregas = new List<Solicitacaoentrega> { new() { Id = 1, ValorFrete = 20m, Status = "CONCLUIDA" } },
                TotalPeriodo = 20m,
                TotalGanho = 100m
            });

        ganhosServiceMock
            .Setup(s => s.GetContasBancarias(ID_ENTREGADOR))
            .Returns(new List<Dadosbancario>
            {
                new()
                {
                    Id = 1, IdPessoa = ID_ENTREGADOR, IdBanco = 1, Agencia = "1234", Conta = "5678-9",
                    NomeTitular = "Entregador", CpfTitular = "00000000010", TipoConta = "C",
                    IdBancoNavigation = new Banco { Id = 1, Nome = "Banco do Brasil" }
                }
            });

        ganhosServiceMock
            .Setup(s => s.GetBancos())
            .Returns(new List<Banco> { new() { Id = 1, Nome = "Banco do Brasil" } });

        mapperMock
            .Setup(m => m.Map<List<SolicitacaoEntregaViewModel>>(It.IsAny<object>()))
            .Returns((object origem) => ((IEnumerable<Solicitacaoentrega>)origem)
                .Select(s => new SolicitacaoEntregaViewModel { Id = s.Id, ValorFrete = s.ValorFrete, Status = s.Status })
                .ToList());

        mapperMock
            .Setup(m => m.Map<List<DadosBancarioViewModel>>(It.IsAny<object>()))
            .Returns(new List<DadosBancarioViewModel>());

        mapperMock
            .Setup(m => m.Map<Dadosbancario>(It.IsAny<object>()))
            .Returns((object origem) =>
            {
                var model = (DadosBancarioViewModel)origem;

                return new Dadosbancario
                {
                    IdBanco = model.IdBanco,
                    Agencia = model.Agencia,
                    Conta = model.Conta,
                    NomeTitular = model.NomeTitular,
                    CpfTitular = model.CpfTitular,
                    TipoConta = model.TipoConta
                };
            });

        controller = new GanhosController(ganhosServiceMock.Object, mapperMock.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { Session = sessao }
        };

        controller.TempData = new TempDataDictionary(
            controller.HttpContext,
            Mock.Of<ITempDataProvider>());
    }

    private void Logar()
    {
        sessao.SetInt32("IdPessoa", ID_ENTREGADOR);
        sessao.SetString("PerfilAtivo", "E");
    }

    [TestMethod]
    public void Index_QuandoNaoEstaLogado_DeveRedirecionarParaLogin()
    {
        var resultado = controller.Index(null, null);

        var redirect = Assert.IsInstanceOfType<RedirectToActionResult>(resultado);
        Assert.AreEqual("Login", redirect.ActionName);
        Assert.AreEqual("Pessoa", redirect.ControllerName);
    }

    [TestMethod]
    public void Index_QuandoPerfilAtivoNaoEhEntregador_DeveRetornar403()
    {
        sessao.SetInt32("IdPessoa", ID_ENTREGADOR);
        sessao.SetString("PerfilAtivo", "S");

        var resultado = controller.Index(null, null);

        var status = Assert.IsInstanceOfType<StatusCodeResult>(resultado);
        Assert.AreEqual(403, status.StatusCode);
    }

    [TestMethod]
    public void Index_QuandoLogado_DeveMostrarResumoDosGanhos()
    {
        Logar();

        var resultado = controller.Index(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));

        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<GanhosViewModel>(view.ViewData.Model);

        Assert.AreEqual(20m, model.TotalPeriodo);
        Assert.AreEqual(100m, model.TotalGanho);
        Assert.HasCount(1, model.Entregas);
        Assert.AreEqual(new DateTime(2026, 11, 1), model.DataInicio);
    }

    [TestMethod]
    public void Index_QuandoPeriodoInvalido_DeveMostrarErroNaView()
    {
        Logar();

        ganhosServiceMock
            .Setup(s => s.ConsultarGanhos(ID_ENTREGADOR, It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
            .Throws(new ArgumentException("A data inicial não pode ser posterior à data final."));

        var resultado = controller.Index(new DateTime(2026, 12, 10), new DateTime(2026, 12, 1));

        Assert.IsInstanceOfType<ViewResult>(resultado);
        Assert.IsFalse(controller.ModelState.IsValid);
    }

    [TestMethod]
    public void CadastrarConta_Get_DeveMostrarBancos()
    {
        Logar();

        var resultado = controller.CadastrarConta();

        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<DadosBancarioViewModel>(view.ViewData.Model);

        Assert.HasCount(1, model.Bancos);
    }

    [TestMethod]
    public void CadastrarConta_Post_QuandoValido_DeveSalvarComIdDoEntregadorERedirecionarParaIndex()
    {
        Logar();

        var model = new DadosBancarioViewModel
        {
            IdBanco = 1,
            TipoConta = "C",
            Agencia = "1234",
            Conta = "5678-9",
            NomeTitular = "Entregador",
            CpfTitular = "000.000.000-10"
        };

        var resultado = controller.CadastrarConta(model);

        var redirect = Assert.IsInstanceOfType<RedirectToActionResult>(resultado);
        Assert.AreEqual(nameof(GanhosController.Index), redirect.ActionName);

        ganhosServiceMock.Verify(
            s => s.CadastrarContaBancaria(It.Is<Dadosbancario>(d => d.IdPessoa == ID_ENTREGADOR && d.IdBanco == 1)),
            Times.Once);
    }

    [TestMethod]
    public void CadastrarConta_Post_QuandoServiceRejeita_DeveVoltarParaViewComErro()
    {
        Logar();

        ganhosServiceMock
            .Setup(s => s.CadastrarContaBancaria(It.IsAny<Dadosbancario>()))
            .Throws(new ArgumentException("CPF do titular inválido."));

        var resultado = controller.CadastrarConta(new DadosBancarioViewModel { IdBanco = 1, TipoConta = "C" });

        var view = Assert.IsInstanceOfType<ViewResult>(resultado);
        var model = Assert.IsInstanceOfType<DadosBancarioViewModel>(view.ViewData.Model);

        Assert.IsFalse(controller.ModelState.IsValid);
        Assert.HasCount(1, model.Bancos);
    }

    private sealed class SessaoDeTeste : ISession
    {
        private readonly Dictionary<string, byte[]> valores = new();

        public bool IsAvailable => true;
        public string Id => "sessao-de-teste";
        public IEnumerable<string> Keys => valores.Keys;

        public void Clear() => valores.Clear();

        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Remove(string key) => valores.Remove(key);

        public void Set(string key, byte[] value) => valores[key] = value;

        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value)
            => valores.TryGetValue(key, out value);
    }
}
