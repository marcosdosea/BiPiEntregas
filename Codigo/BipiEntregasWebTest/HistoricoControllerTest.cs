
using AutoMapper;
using BipiEntregasWeb.Controllers;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Buffers.Binary;
using System.Text;

namespace BipiEntregasWebTest
{
    [TestClass]
    public class HistoricoControllerTest
    {
        private Mock<ISolicitacaoEntregaService> serviceMock = null!;
        private Mock<IMapper> mapperMock = null!;
        private Mock<ISession> sessionMock = null!;
        private HistoricoController controller = null!;

        private Dictionary<string, byte[]> dadosSessao = null!;

        [TestInitialize]
        public void Inicializar()
        {
            serviceMock = new Mock<ISolicitacaoEntregaService>();
            mapperMock = new Mock<IMapper>();
            sessionMock = new Mock<ISession>();

            dadosSessao = new Dictionary<string, byte[]>();

            sessionMock
                .Setup(s => s.TryGetValue(
                    It.IsAny<string>(),
                    out It.Ref<byte[]?>.IsAny))
                .Returns((string chave, out byte[]? valor) =>
                {
                    return dadosSessao.TryGetValue(chave, out valor);
                });

            var httpContext = new DefaultHttpContext
            {
                Session = sessionMock.Object
            };

            controller = new HistoricoController(
                serviceMock.Object,
                mapperMock.Object);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };
        }

        // MÉTODOS AUXILIARES

        private void ConfigurarSessao(int idPessoa, string perfil)
        {
            var idBytes = new byte[4];

            BinaryPrimitives.WriteInt32BigEndian(
                idBytes,
                idPessoa);

            dadosSessao["IdPessoa"] = idBytes;
            dadosSessao["PerfilAtivo"] =
                Encoding.UTF8.GetBytes(perfil);
        }

        private static Solicitacaoentrega NovaEntrega(
            uint id,
            uint idSolicitante = 10,
            string status = "CONCLUIDA")
        {
            return new Solicitacaoentrega
            {
                Id = id,
                IdSolicitante = idSolicitante,
                Status = status,
                DataCriacao = new DateTime(2026, 12, 1),
                ValorFrete = 20.00m
            };
        }

        private static SolicitacaoEntregaViewModel NovoViewModel(
            uint id,
            uint idSolicitante = 10,
            string status = "CONCLUIDA")
        {
            return new SolicitacaoEntregaViewModel
            {
                Id = id,
                IdSolicitante = idSolicitante,
                Status = status,
                DataCriacao = new DateTime(2026, 12, 1),
                ValorFrete = 20.00m
            };
        }

        private void VerificarQueServiceNaoFoiConsultado()
        {
            serviceMock.Verify(
                s => s.GetHistory(
                    It.IsAny<uint>(),
                    It.IsAny<string>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<string?>()),
                Times.Never);
        }

        // ========================================
        // TESTES DO INDEX
        // ========================================

        [TestMethod]
        public void Index_QuandoUsuarioNaoAutenticado_DeveRedirecionarParaLogin()
        {
            // Arrange
            // Nenhuma sessão autenticada.

            // Act
            var resultado = controller.Index(null, null, null);

            // Assert
            var redirect = resultado as RedirectToActionResult;

            Assert.IsNotNull(redirect);
            Assert.AreEqual("Login", redirect.ActionName);
            Assert.AreEqual("Pessoa", redirect.ControllerName);

            VerificarQueServiceNaoFoiConsultado();
        }

        [TestMethod]
        public void Index_QuandoPerfilNaoAutorizado_DeveRetornar403()
        {
            // Arrange
            ConfigurarSessao(10, "A");

            // Act
            var resultado = controller.Index(null, null, null);

            // Assert
            var status = resultado as StatusCodeResult;

            Assert.IsNotNull(status);
            Assert.AreEqual(403, status.StatusCode);

            VerificarQueServiceNaoFoiConsultado();
        }

        [TestMethod]
        public void Index_QuandoSolicitanteAutenticado_DeveRetornarHistorico()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            var entregas = new List<Solicitacaoentrega>
            {
                NovaEntrega(1),
                NovaEntrega(2)
            };

            var viewModels = new List<SolicitacaoEntregaViewModel>
            {
                NovoViewModel(1),
                NovoViewModel(2)
            };

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", null, null, null))
                .Returns(entregas);

            mapperMock
                .Setup(m => m.Map<List<SolicitacaoEntregaViewModel>>(
                    It.IsAny<object>()))
                .Returns(viewModels);

            // Act
            var resultado = controller.Index(null, null, null);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.AreSame(viewModels, view.Model);
            Assert.HasCount(2, viewModels);

            serviceMock.Verify(
                s => s.GetHistory(10u, "S", null, null, null),
                Times.Once);
        }

        [TestMethod]
        public void Index_QuandoEntregadorAutenticado_DeveRetornarHistorico()
        {
            // Arrange
            ConfigurarSessao(20, "E");

            var entregas = new List<Solicitacaoentrega>
            {
                NovaEntrega(3)
            };

            var viewModels = new List<SolicitacaoEntregaViewModel>
            {
                NovoViewModel(3)
            };

            serviceMock
                .Setup(s => s.GetHistory(
                    20u, "E", null, null, null))
                .Returns(entregas);

            mapperMock
                .Setup(m => m.Map<List<SolicitacaoEntregaViewModel>>(
                    It.IsAny<object>()))
                .Returns(viewModels);

            // Act
            var resultado = controller.Index(null, null, null);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.AreSame(viewModels, view.Model);

            serviceMock.Verify(
                s => s.GetHistory(20u, "E", null, null, null),
                Times.Once);
        }

        [TestMethod]
        public void Index_QuandoNaoExistemEntregas_DeveRetornarListaVazia()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", null, null, null))
                .Returns(new List<Solicitacaoentrega>());

            mapperMock
                .Setup(m => m.Map<List<SolicitacaoEntregaViewModel>>(
                    It.IsAny<object>()))
                .Returns(new List<SolicitacaoEntregaViewModel>());

            // Act
            var resultado = controller.Index(null, null, null);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);

            var modelo =
                view.Model as List<SolicitacaoEntregaViewModel>;

            Assert.IsNotNull(modelo);
            Assert.IsEmpty(modelo);

            serviceMock.Verify(
                s => s.GetHistory(10u, "S", null, null, null),
                Times.Once);
        }

        [TestMethod]
        public void Index_QuandoFiltroPorPeriodo_DeveRepassarDatasAoService()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            var inicio = new DateTime(2026, 11, 1);
            var fim = new DateTime(2026, 11, 30);

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", inicio, fim, null))
                .Returns(new List<Solicitacaoentrega>());

            // Act
            controller.Index(inicio, fim, null);

            // Assert
            serviceMock.Verify(
                s => s.GetHistory(
                    10u, "S", inicio, fim, null),
                Times.Once);
        }

        [TestMethod]
        public void Index_QuandoFiltroPorStatus_DeveRepassarStatusAoService()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", null, null, "CONCLUIDA"))
                .Returns(new List<Solicitacaoentrega>());

            // Act
            controller.Index(null, null, "CONCLUIDA");

            // Assert
            serviceMock.Verify(
                s => s.GetHistory(
                    10u, "S", null, null, "CONCLUIDA"),
                Times.Once);
        }

        [TestMethod]
        public void Index_QuandoFiltrosCombinados_DeveRepassarTodosAoService()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            var inicio = new DateTime(2026, 10, 1);
            var fim = new DateTime(2026, 10, 31);

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", inicio, fim, "CANCELADA"))
                .Returns(new List<Solicitacaoentrega>());

            // Act
            controller.Index(inicio, fim, "CANCELADA");

            // Assert
            serviceMock.Verify(
                s => s.GetHistory(
                    10u, "S", inicio, fim, "CANCELADA"),
                Times.Once);
        }

        [TestMethod]
        public void Index_QuandoPeriodoInvalido_DeveRetornarViewComErro()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            var inicio = new DateTime(2026, 12, 10);
            var fim = new DateTime(2026, 12, 1);

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", inicio, fim, null))
                .Throws(new ArgumentException(
                    "A data inicial não pode ser posterior à data final."));

            // Act
            var resultado = controller.Index(inicio, fim, null);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.IsFalse(controller.ModelState.IsValid);

            var modelo =
                view.Model as List<SolicitacaoEntregaViewModel>;

            Assert.IsNotNull(modelo);
            Assert.IsEmpty(modelo);
        }

        [TestMethod]
        public void Index_QuandoStatusInvalido_DeveRetornarViewComErro()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            serviceMock
                .Setup(s => s.GetHistory(
                    10u, "S", null, null, "INVALIDO"))
                .Throws(new ArgumentException(
                    "Status inválido para o histórico."));

            // Act
            var resultado = controller.Index(
                null, null, "INVALIDO");

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.IsFalse(controller.ModelState.IsValid);

            var modelo =
                view.Model as List<SolicitacaoEntregaViewModel>;

            Assert.IsNotNull(modelo);
            Assert.IsEmpty(modelo);
        }

        // ========================================
        // TESTES DO DETAILS
        // ========================================

        [TestMethod]
        public void Details_QuandoUsuarioNaoAutenticado_DeveRedirecionarParaLogin()
        {
            // Arrange
            // Sessão não autenticada.

            // Act
            var resultado = controller.Details(1);

            // Assert
            var redirect = resultado as RedirectToActionResult;

            Assert.IsNotNull(redirect);
            Assert.AreEqual("Login", redirect.ActionName);
            Assert.AreEqual("Pessoa", redirect.ControllerName);

            serviceMock.Verify(
                s => s.GetHistoryDetails(
                    It.IsAny<uint>(),
                    It.IsAny<uint>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [TestMethod]
        public void Details_QuandoPerfilNaoAutorizado_DeveRetornar403()
        {
            // Arrange
            ConfigurarSessao(10, "A");

            // Act
            var resultado = controller.Details(1);

            // Assert
            var status = resultado as StatusCodeResult;

            Assert.IsNotNull(status);
            Assert.AreEqual(403, status.StatusCode);

            serviceMock.Verify(
                s => s.GetHistoryDetails(
                    It.IsAny<uint>(),
                    It.IsAny<uint>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [TestMethod]
        public void Details_QuandoIdEhZero_DeveRetornarBadRequest()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            // Act
            var resultado = controller.Details(0);

            // Assert
            Assert.IsInstanceOfType<BadRequestResult>(resultado);

            serviceMock.Verify(
                s => s.GetHistoryDetails(
                    It.IsAny<uint>(),
                    It.IsAny<uint>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [TestMethod]
        public void Details_QuandoEntregaExiste_DeveRetornarViewComDados()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            var entrega = NovaEntrega(5);
            var viewModel = NovoViewModel(5);

            serviceMock
                .Setup(s => s.GetHistoryDetails(5u, 10u, "S"))
                .Returns(entrega);

            mapperMock
                .Setup(m => m.Map<SolicitacaoEntregaViewModel>(
                    entrega))
                .Returns(viewModel);

            // Act
            var resultado = controller.Details(5);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.AreSame(viewModel, view.Model);

            serviceMock.Verify(
                s => s.GetHistoryDetails(5u, 10u, "S"),
                Times.Once);

            mapperMock.Verify(
                m => m.Map<SolicitacaoEntregaViewModel>(
                    entrega),
                Times.Once);
        }

        [TestMethod]
        public void Details_QuandoEntregaNaoExiste_DeveRetornarNotFound()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            serviceMock
                .Setup(s => s.GetHistoryDetails(999u, 10u, "S"))
                .Returns((Solicitacaoentrega?)null);

            // Act
            var resultado = controller.Details(999);

            // Assert
            Assert.IsInstanceOfType<NotFoundResult>(resultado);

            mapperMock.Verify(
                m => m.Map<SolicitacaoEntregaViewModel>(
                    It.IsAny<object>()),
                Times.Never);
        }

        [TestMethod]
        public void Details_QuandoEntregaNaoPertenceAoUsuario_DeveRetornarNotFound()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            // O Service recusa entregar registros não autorizados.
            serviceMock
                .Setup(s => s.GetHistoryDetails(50u, 10u, "S"))
                .Returns((Solicitacaoentrega?)null);

            // Act
            var resultado = controller.Details(50);

            // Assert
            Assert.IsInstanceOfType<NotFoundResult>(resultado);

            serviceMock.Verify(
                s => s.GetHistoryDetails(50u, 10u, "S"),
                Times.Once);

            mapperMock.Verify(
                m => m.Map<SolicitacaoEntregaViewModel>(
                    It.IsAny<object>()),
                Times.Never);
        }

        [TestMethod]
        public void Details_QuandoEntregadorAutenticado_DeveConsultarComPerfilCorreto()
        {
            // Arrange
            ConfigurarSessao(20, "E");

            var entrega = NovaEntrega(7);
            var viewModel = NovoViewModel(7);

            serviceMock
                .Setup(s => s.GetHistoryDetails(7u, 20u, "E"))
                .Returns(entrega);

            mapperMock
                .Setup(m => m.Map<SolicitacaoEntregaViewModel>(
                    entrega))
                .Returns(viewModel);

            // Act
            var resultado = controller.Details(7);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.AreSame(viewModel, view.Model);

            serviceMock.Verify(
                s => s.GetHistoryDetails(7u, 20u, "E"),
                Times.Once);
        }

        // ========================================
        // TESTES DO COMPROVANTE
        // ========================================

        [TestMethod]
        public void Comprovante_QuandoUsuarioNaoAutenticado_DeveRedirecionarParaLogin()
        {
            // Act
            var resultado = controller.Comprovante(5);

            // Assert
            var redirect = resultado as RedirectToActionResult;

            Assert.IsNotNull(redirect);
            Assert.AreEqual("Login", redirect.ActionName);
            Assert.AreEqual("Pessoa", redirect.ControllerName);

            serviceMock.Verify(
                s => s.GetHistoryDetails(
                    It.IsAny<uint>(),
                    It.IsAny<uint>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [TestMethod]
        public void Comprovante_QuandoPerfilNaoAutorizado_DeveRetornar403()
        {
            // Arrange
            ConfigurarSessao(10, "A");

            // Act
            var resultado = controller.Comprovante(5);

            // Assert
            var status = resultado as StatusCodeResult;

            Assert.IsNotNull(status);
            Assert.AreEqual(403, status.StatusCode);

            serviceMock.Verify(
                s => s.GetHistoryDetails(
                    It.IsAny<uint>(),
                    It.IsAny<uint>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [TestMethod]
        public void Comprovante_QuandoIdEhZero_DeveRetornarBadRequest()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            // Act
            var resultado = controller.Comprovante(0);

            // Assert
            Assert.IsInstanceOfType(resultado, typeof(BadRequestResult));

            serviceMock.Verify(
                s => s.GetHistoryDetails(
                    It.IsAny<uint>(),
                    It.IsAny<uint>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [TestMethod]
        public void Comprovante_QuandoEntregaPertenceAoSolicitante_DeveRetornarViewComDados()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            var entrega = NovaEntrega(5);
            var viewModel = NovoViewModel(5);

            serviceMock
                .Setup(s => s.GetHistoryDetails(5u, 10u, "S"))
                .Returns(entrega);

            mapperMock
                .Setup(m => m.Map<SolicitacaoEntregaViewModel>(
                    entrega))
                .Returns(viewModel);

            // Act
            var resultado = controller.Comprovante(5);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.AreSame(viewModel, view.Model);
            Assert.IsInstanceOfType(
                view.ViewData["DataEmissao"],
                typeof(DateTime));

            serviceMock.Verify(
                s => s.GetHistoryDetails(5u, 10u, "S"),
                Times.Once);
        }

        [TestMethod]
        public void Comprovante_QuandoEntregadorAutenticado_DeveConsultarComPerfilCorreto()
        {
            // Arrange
            ConfigurarSessao(20, "E");

            var entrega = NovaEntrega(7);
            var viewModel = NovoViewModel(7);

            serviceMock
                .Setup(s => s.GetHistoryDetails(7u, 20u, "E"))
                .Returns(entrega);

            mapperMock
                .Setup(m => m.Map<SolicitacaoEntregaViewModel>(
                    entrega))
                .Returns(viewModel);

            // Act
            var resultado = controller.Comprovante(7);

            // Assert
            var view = resultado as ViewResult;

            Assert.IsNotNull(view);
            Assert.AreSame(viewModel, view.Model);

            serviceMock.Verify(
                s => s.GetHistoryDetails(7u, 20u, "E"),
                Times.Once);
        }

        [TestMethod]
        public void Comprovante_QuandoEntregaNaoPertenceAoUsuario_DeveRetornarNotFound()
        {
            // Arrange
            ConfigurarSessao(10, "S");

            // O Service retorna null para entregas de outro usuário
            // ou inexistentes.
            serviceMock
                .Setup(s => s.GetHistoryDetails(99u, 10u, "S"))
                .Returns((Solicitacaoentrega?)null);

            // Act
            var resultado = controller.Comprovante(99);

            // Assert
            Assert.IsInstanceOfType(resultado, typeof(NotFoundResult));

            mapperMock.Verify(
                m => m.Map<SolicitacaoEntregaViewModel>(
                    It.IsAny<object>()),
                Times.Never);
        }
    }
}
