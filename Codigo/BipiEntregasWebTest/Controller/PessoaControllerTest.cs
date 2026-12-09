using Microsoft.AspNetCore.Authentication;

using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using AutoMapper;
using Core;
using Core.Service;
using BipiEntregasWeb.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace BipiEntregasWeb.Controllers.Tests;

[TestClass]
public class PessoaControllerTests
{
    private Mock<IPessoaService> pessoaServiceMock = null!;
    private Mock<IMapper> mapperMock = null!;
    private PessoaController controller = null!;
    private SessaoDeTeste sessao = null!;

    [TestInitialize]
    public void Inicializar()
    {
        pessoaServiceMock = new Mock<IPessoaService>();
        mapperMock = new Mock<IMapper>();

        pessoaServiceMock
            .Setup(service => service.GetAll())
            .Returns(ObterPessoasDeTeste());

        pessoaServiceMock
            .Setup(service => service.GetAll("A"))
            .Returns(ObterPessoasDeTeste()
                .Where(pessoa => pessoa.Status == "A")
                .ToList());

        pessoaServiceMock
            .Setup(service => service.Get(1))
            .Returns(ObterPessoaAlvo());

        pessoaServiceMock
            .Setup(service => service.Get(999))
            .Returns((Pessoa?)null);

        mapperMock
            .Setup(mapper => mapper.Map<List<PessoaViewModel>>(
                It.IsAny<object>()))
            .Returns((object origem) =>
            {
                var pessoas = (IEnumerable<Pessoa>)origem;

                return pessoas.Select(MapearPessoa).ToList();
            });

        mapperMock
            .Setup(mapper => mapper.Map<PessoaViewModel>(
                It.IsAny<object>()))
            .Returns((object origem) =>
                MapearPessoa((Pessoa)origem));

        controller = new PessoaController(
            pessoaServiceMock.Object,
            mapperMock.Object);

        // Sessão em memória, usada pelo Login (perfil ativo - UC07).
        sessao = new SessaoDeTeste();

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                Session = sessao
            }
        };

        // TempData usado nas mensagens de confirmação (CSU11 - passo 5).
        controller.TempData = new TempDataDictionary(
            controller.ControllerContext.HttpContext,
            Mock.Of<ITempDataProvider>());
    }

    // =========================================================
    // INDEX
    // =========================================================

    [TestMethod]
    public void Index_QuandoChamado_DeveRetornarViewComTodasAsPessoas()
    {
        // Act
        var resultado = controller.Index();

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        var pessoas = Assert.IsInstanceOfType<List<PessoaViewModel>>(
            viewResult.ViewData.Model);

        Assert.AreEqual(4, pessoas.Count);

        Assert.IsTrue(pessoas.All(pessoa =>
            !string.IsNullOrEmpty(pessoa.Nome)));

        CollectionAssert.AreEquivalent(
            new[] { "S", "E", "A", "S" },
            pessoas.Select(pessoa => pessoa.Papel).ToList());

        pessoaServiceMock.Verify(
            service => service.GetAll(),
            Times.Once);
    }

    [TestMethod]
    public void Index_QuandoNaoExistemPessoas_DeveRetornarViewComColecaoVazia()
    {
        // Arrange
        pessoaServiceMock
            .Setup(service => service.GetAll())
            .Returns(Array.Empty<Pessoa>());

        // Act
        var resultado = controller.Index();

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        var pessoas = Assert.IsInstanceOfType<List<PessoaViewModel>>(
            viewResult.ViewData.Model);

        Assert.IsEmpty(pessoas);

        pessoaServiceMock.Verify(
            service => service.GetAll(),
            Times.Once);
    }

    // =========================================================
    // DETAILS
    // =========================================================

    [TestMethod]
    public void Details_QuandoPessoaExiste_DeveRetornarViewComPessoa()
    {
        // Act
        var resultado = controller.Details(1);

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        var pessoa = Assert.IsInstanceOfType<PessoaViewModel>(
            viewResult.ViewData.Model);

        Assert.AreEqual(1u, pessoa.Id);
        Assert.AreEqual("Ana Souza", pessoa.Nome);
        Assert.AreEqual("S", pessoa.Papel);
        Assert.AreEqual("A", pessoa.Status);

        pessoaServiceMock.Verify(
            service => service.Get(1),
            Times.Once);
    }

    [TestMethod]
    public void Details_QuandoPessoaNaoExiste_DeveRetornarNotFound()
    {
        // Act
        var resultado = controller.Details(999);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);

        pessoaServiceMock.Verify(
            service => service.Get(999),
            Times.Once);

        mapperMock.Verify(
            mapper => mapper.Map<PessoaViewModel>(
                It.IsAny<object>()),
            Times.Never);
    }

    // =========================================================
    // CREATE - GET
    // =========================================================

    [TestMethod]
    public void Create_ComSessaoAtiva_AbreTelaDeCadastro()
    {
        controller.HttpContext.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(authenticationType: "teste"));

        var resultado = Assert.IsInstanceOfType<ViewResult>(controller.Create());

        Assert.IsInstanceOfType<CadastroPessoaViewModel>(resultado.Model);
    }

    [TestMethod]
    public async Task SairParaCadastro_EncerraSessaoERetornaAoFormulario()
    {
        var autenticacao = ConfigurarAutenticacao();
        sessao.SetString("PerfilAtivo", "A");

        var resultado = Assert.IsInstanceOfType<RedirectToActionResult>(await controller.SairParaCadastro());

        Assert.AreEqual(nameof(PessoaController.Create), resultado.ActionName);
        Assert.IsNull(sessao.GetString("PerfilAtivo"));
        autenticacao.Verify(s => s.SignOutAsync(controller.HttpContext, "Cookies",
            It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [TestMethod]
    public void Create_GetRetornaModeloDeCadastro()
    {
        var view = Assert.IsInstanceOfType<ViewResult>(controller.Create());
        Assert.IsInstanceOfType<CadastroPessoaViewModel>(view.Model);
    }

    [TestMethod]
    [DataRow("S", "Inicio", "Solicitante")]
    [DataRow("E", "ConcluirCadastro", "Entregador")]
    public async Task Cadastro_Valido_PersisteSomenteNoEndereco(
        string papel, string acao, string destino)
    {
        ConfigurarAutenticacao();
        var modelo = CriarModeloDeNovaPessoa(papel);
        pessoaServiceMock.Setup(s => s.GerarHashSenha(It.IsAny<Pessoa>(), modelo.Senha))
            .Returns("hash-de-teste");
        pessoaServiceMock.Setup(s => s.Create(It.IsAny<Pessoa>())).Returns(42u);

        var etapa = Assert.IsInstanceOfType<RedirectToActionResult>(controller.Create(modelo));
        Assert.AreEqual(nameof(PessoaController.Endereco), etapa.ActionName);
        pessoaServiceMock.Verify(s => s.Create(It.IsAny<Pessoa>()), Times.Never);
        Assert.IsFalse(sessao.GetString("CadastroPendente")!.Contains(modelo.Senha, StringComparison.Ordinal));

        var final = Assert.IsInstanceOfType<RedirectToActionResult>(await controller.Endereco(
            new CadastroEnderecoViewModel { Cep = "49000000", Cidade = "Aracaju", Rua = "Rua A", Numero = "1" }));
        Assert.AreEqual(acao, final.ActionName);
        Assert.AreEqual(destino, final.ControllerName);
        pessoaServiceMock.Verify(s => s.Create(It.Is<Pessoa>(p =>
            p.Papel == "S" && p.Status == "A" && p.SenhaHash == "hash-de-teste" &&
            p.Cpf == modelo.Cpf && p.Cep == "49000000")), Times.Once);
        Assert.AreEqual(42, sessao.GetInt32("IdPessoa"));
        Assert.IsNull(sessao.GetString("CadastroPendente"));
    }

    [TestMethod]
    public async Task Endereco_SemPrimeiraEtapa_RedirecionaAoInicioDoCadastro()
    {
        var resultado = Assert.IsInstanceOfType<RedirectToActionResult>(
            await controller.Endereco(new CadastroEnderecoViewModel()));
        Assert.AreEqual(nameof(PessoaController.Create), resultado.ActionName);
        pessoaServiceMock.Verify(s => s.Create(It.IsAny<Pessoa>()), Times.Never);
    }

    [TestMethod]
    public void Create_RecusaDataFuturaEPerfilInvalido()
    {
        var modelo = CriarModeloDeNovaPessoa("A");
        modelo.DataNascimento = DateTime.Today.AddDays(1);
        Assert.IsInstanceOfType<ViewResult>(controller.Create(modelo));
        Assert.IsTrue(controller.ModelState.ContainsKey(nameof(modelo.Papel)));
        Assert.IsTrue(controller.ModelState.ContainsKey(nameof(modelo.DataNascimento)));
        pessoaServiceMock.Verify(s => s.GerarHashSenha(It.IsAny<Pessoa>(), It.IsAny<string>()), Times.Never);
    }

    // =========================================================
    // EDIT - GET
    // =========================================================

    [TestMethod]
    public void Edit_QuandoPessoaExiste_DeveRetornarViewComPessoa()
    {
        // Act
        var resultado = controller.Edit(1);

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        var pessoa = Assert.IsInstanceOfType<PessoaViewModel>(
            viewResult.ViewData.Model);

        Assert.AreEqual(1u, pessoa.Id);
        Assert.AreEqual("Ana Souza", pessoa.Nome);

        pessoaServiceMock.Verify(
            service => service.Get(1),
            Times.Once);
    }

    [TestMethod]
    public void Edit_QuandoPessoaNaoExiste_DeveRetornarNotFound()
    {
        // Act
        var resultado = controller.Edit(999);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);

        pessoaServiceMock.Verify(
            service => service.Get(999),
            Times.Once);
    }

    // =========================================================
    // EDIT - POST
    // =========================================================

    [TestMethod]
    public void Edit_QuandoModeloValido_DeveAtualizarPessoaERedirecionarParaIndex()
    {
        // Arrange
        var modelo = CriarModeloDePessoaExistente();
        ValidarModelo(modelo);

        Pessoa? pessoaEditada = null;

        pessoaServiceMock
            .Setup(service => service.Edit(It.IsAny<Pessoa>()))
            .Callback<Pessoa>(pessoa =>
                pessoaEditada = pessoa);

        // Act
        var resultado = controller.Edit(modelo.Id, modelo);

        // Assert
        VerificarRedirecionamentoParaIndex(resultado);

        Assert.IsNotNull(pessoaEditada);

        Assert.AreEqual(modelo.Id, pessoaEditada.Id);
        Assert.AreEqual(modelo.Nome, pessoaEditada.Nome);
        Assert.AreEqual(modelo.Email, pessoaEditada.Email);
        Assert.AreEqual(modelo.Telefone, pessoaEditada.Telefone);
        Assert.AreEqual(
            modelo.DataNascimento,
            pessoaEditada.DataNascimento);

        // CPF e perfil não são alterados na edição.
        Assert.AreEqual("12345678901", pessoaEditada.Cpf);
        Assert.AreEqual("S", pessoaEditada.Papel);

        pessoaServiceMock.Verify(
            service => service.Get(modelo.Id),
            Times.Once);

        pessoaServiceMock.Verify(
            service => service.Edit(It.IsAny<Pessoa>()),
            Times.Once);
    }

    [TestMethod]
    public void Edit_QuandoIdsForemDiferentes_DeveRetornarBadRequest()
    {
        // Arrange
        var modelo = CriarModeloDePessoaExistente();

        // Act
        var resultado = controller.Edit(999, modelo);

        // Assert
        Assert.IsInstanceOfType<BadRequestResult>(resultado);

        pessoaServiceMock.Verify(
            service => service.Get(It.IsAny<uint>()),
            Times.Never);

        pessoaServiceMock.Verify(
            service => service.Edit(It.IsAny<Pessoa>()),
            Times.Never);
    }

    [TestMethod]
    public void Edit_QuandoModeloInvalido_NaoDeveAtualizarPessoa()
    {
        // Arrange
        var modelo = CriarModeloDePessoaExistente();

        controller.ModelState.AddModelError(
            nameof(PessoaViewModel.Nome),
            "Informe o nome.");

        // Act
        var resultado = controller.Edit(modelo.Id, modelo);

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        Assert.AreSame(modelo, viewResult.ViewData.Model);

        pessoaServiceMock.Verify(
            service => service.Get(It.IsAny<uint>()),
            Times.Never);

        pessoaServiceMock.Verify(
            service => service.Edit(It.IsAny<Pessoa>()),
            Times.Never);
    }

    [TestMethod]
    public void Edit_Post_QuandoPessoaNaoExiste_DeveRetornarNotFound()
    {
        // Arrange
        var modelo = CriarModeloDePessoaExistente();
        modelo.Id = 999;

        ValidarModelo(modelo);

        // Act
        var resultado = controller.Edit(999, modelo);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);

        pessoaServiceMock.Verify(
            service => service.Get(999),
            Times.Once);

        pessoaServiceMock.Verify(
            service => service.Edit(It.IsAny<Pessoa>()),
            Times.Never);
    }

    [TestMethod]
    public void Edit_QuandoOcorrerErroNoBanco_DeveRetornarViewComMensagemDeErro()
    {
        // Arrange
        var modelo = CriarModeloDePessoaExistente();
        ValidarModelo(modelo);

        pessoaServiceMock
            .Setup(service => service.Edit(It.IsAny<Pessoa>()))
            .Throws(new DbUpdateException("Erro ao salvar"));

        // Act
        var resultado = controller.Edit(modelo.Id, modelo);

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        Assert.AreSame(modelo, viewResult.ViewData.Model);

        Assert.IsTrue(controller.ModelState.ContainsKey(string.Empty));
    }

    // =========================================================
    // DELETE - GET
    // =========================================================

    [TestMethod]
    public void Delete_QuandoPessoaExiste_DeveRetornarViewComPessoa()
    {
        // Act
        var resultado = controller.Delete(1);

        // Assert
        var viewResult = Assert.IsInstanceOfType<ViewResult>(resultado);

        var pessoa = Assert.IsInstanceOfType<PessoaViewModel>(
            viewResult.ViewData.Model);

        Assert.AreEqual(1u, pessoa.Id);
        Assert.AreEqual("Ana Souza", pessoa.Nome);

        pessoaServiceMock.Verify(
            service => service.Get(1),
            Times.Once);
    }

    [TestMethod]
    public void Delete_QuandoPessoaNaoExiste_DeveRetornarNotFound()
    {
        // Act
        var resultado = controller.Delete(999);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);

        pessoaServiceMock.Verify(
            service => service.Get(999),
            Times.Once);
    }

    // =========================================================
    // DELETE - POST
    // =========================================================

    [TestMethod]
    public void Delete_QuandoPessoaExiste_DeveDesativarERedirecionarParaIndex()
    {
        // Arrange
        var collectionMock = new Mock<IFormCollection>();

        // Act
        var resultado = controller.Delete(1, collectionMock.Object);

        // Assert
        VerificarRedirecionamentoParaIndex(resultado);

        pessoaServiceMock.Verify(
            service => service.Get(1),
            Times.Once);

        pessoaServiceMock.Verify(
            service => service.Delete(1),
            Times.Once);
    }

    [TestMethod]
    public void Delete_QuandoPessoaNaoExiste_NaoDeveDesativar()
    {
        // Arrange
        var collectionMock = new Mock<IFormCollection>();

        // Act
        var resultado = controller.Delete(999, collectionMock.Object);

        // Assert
        Assert.IsInstanceOfType<NotFoundResult>(resultado);

        pessoaServiceMock.Verify(
            service => service.Delete(It.IsAny<uint>()),
            Times.Never);
    }

    // =========================================================
    // LOGIN - GET
    // =========================================================

    [TestMethod]
    public void Login_QuandoRequisicaoGet_DeveRetornarView()
    {
        // Act
        var resultado = controller.Login();

        // Assert
        Assert.IsInstanceOfType<ViewResult>(resultado);
    }

    // =========================================================
    // LOGIN - POST (perfil ativo na sessão - UC07)
    // =========================================================

    [TestMethod]
    [DataRow("S", "Solicitante", "Inicio")]
    [DataRow("A", "Administrador", "Index")]
    [DataRow("E", "Home", "Index")]
    public async Task Login_ComPerfilAtivo_RedirecionaParaAreaCorrespondente(
        string perfil, string destino, string acao)
    {
        ConfigurarAutenticacao();
        var pessoa = ObterPessoaAlvo();
        pessoa.PessoaPerfis.Add(new PessoaPerfil { Papel = perfil, Status = "A" });
        pessoaServiceMock.Setup(s => s.Autenticar(pessoa.Email, "senha-teste")).Returns(pessoa);

        var resultado = Assert.IsInstanceOfType<RedirectToActionResult>(
            await controller.Login(pessoa.Email, "senha-teste"));
        Assert.AreEqual(destino, resultado.ControllerName);
        Assert.AreEqual(acao, resultado.ActionName);
        Assert.AreEqual(perfil, sessao.GetString("PerfilAtivo"));
    }

    [TestMethod]
    public async Task Login_ComSenhaInvalida_NaoAutentica()
    {
        Assert.IsInstanceOfType<ViewResult>(await controller.Login("ana@email.com", "incorreta"));
        Assert.IsTrue(controller.ModelState.ContainsKey(string.Empty));
        Assert.IsNull(sessao.GetString("PerfilAtivo"));
    }

    private Mock<IAuthenticationService> ConfigurarAutenticacao()
    {
        var autenticacao = new Mock<IAuthenticationService>();
        autenticacao.Setup(s => s.SignInAsync(
            It.IsAny<HttpContext>(), It.IsAny<string>(),
            It.IsAny<System.Security.Claims.ClaimsPrincipal>(), It.IsAny<AuthenticationProperties>()))
            .Returns(Task.CompletedTask);
        autenticacao.Setup(s => s.SignOutAsync(
            It.IsAny<HttpContext>(), It.IsAny<string>(), It.IsAny<AuthenticationProperties>()))
            .Returns(Task.CompletedTask);
        var servicos = new Mock<IServiceProvider>();
        servicos.Setup(s => s.GetService(typeof(IAuthenticationService))).Returns(autenticacao.Object);
        controller.HttpContext.RequestServices = servicos.Object;
        controller.Url = Mock.Of<IUrlHelper>();
        return autenticacao;
    }

    // =========================================================
    // MÉTODOS AUXILIARES
    // =========================================================

    private static void VerificarRedirecionamentoParaIndex(
        IActionResult resultado)
    {
        var redirectResult =
            Assert.IsInstanceOfType<RedirectToActionResult>(resultado);

        Assert.IsNull(redirectResult.ControllerName);

        Assert.AreEqual(
            nameof(PessoaController.Index),
            redirectResult.ActionName);
    }

    private static CadastroPessoaViewModel CriarModeloDeNovaPessoa(string papel)
    {
        return new CadastroPessoaViewModel
        {
            Nome = "Maria Oliveira",
            Cpf = "11122233344",
            Email = "maria@email.com",
            Telefone = "79999999999",
            DataNascimento = new DateTime(1995, 5, 10),
            Papel = papel,
            Senha = "senha-de-teste",
            ConfirmarSenha = "senha-de-teste",
            AceitouTermos = true
        };
    }

    private static PessoaViewModel CriarModeloDePessoaExistente()
    {
        return new PessoaViewModel
        {
            Id = 1,
            Nome = "Ana Souza Atualizada",
            Cpf = "12345678901",
            Email = "ana.atualizada@email.com",
            Telefone = "79911112222",
            DataNascimento = new DateTime(1996, 6, 20),
            Papel = "S",
            Status = "A"
        };
    }

    private static Pessoa ObterPessoaAlvo()
    {
        return new Pessoa
        {
            Id = 1,
            Nome = "Ana Souza",
            Cpf = "12345678901",
            Email = "ana@email.com",
            Telefone = "79999999999",
            DataNascimento = new DateTime(1996, 6, 20),
            Papel = "S",
            Status = "A"
        };
    }

    private static IEnumerable<Pessoa> ObterPessoasDeTeste()
    {
        return
        [
            ObterPessoaAlvo(),
            new Pessoa
            {
                Id = 2,
                Nome = "Carlos Silva",
                Cpf = "98765432100",
                Email = "carlos@email.com",
                Telefone = "79988887777",
                DataNascimento = new DateTime(1990, 3, 15),
                Veiculo = "Motocicleta",
                Placa = "ABC1234",
                Cnh = "12345678901",
                Papel = "E",
                Status = "A"
            },
            new Pessoa
            {
                Id = 3,
                Nome = "Admin BiPi",
                Cpf = "44455566677",
                Email = "admin@email.com",
                Telefone = "79977776666",
                DataNascimento = new DateTime(1988, 1, 1),
                Papel = "A",
                Status = "A"
            },
            new Pessoa
            {
                Id = 4,
                Nome = "Rita Lima",
                Cpf = "55566677788",
                Email = "rita@email.com",
                Telefone = "79966665555",
                DataNascimento = new DateTime(1999, 9, 9),
                Papel = "S",
                Status = "I"
            }
        ];
    }

    private static PessoaViewModel MapearPessoa(Pessoa pessoa)
    {
        return new PessoaViewModel
        {
            Id = pessoa.Id,
            Nome = pessoa.Nome,
            Cpf = pessoa.Cpf,
            Email = pessoa.Email,
            Telefone = pessoa.Telefone,
            DataNascimento = pessoa.DataNascimento,
            Papel = pessoa.Papel,
            Status = pessoa.Status
        };
    }

    private void ValidarModelo(PessoaViewModel modelo)
    {
        var resultados = new List<ValidationResult>();

        var contexto = new ValidationContext(modelo);

        Validator.TryValidateObject(
            modelo,
            contexto,
            resultados,
            validateAllProperties: true);

        foreach (var resultado in resultados)
        {
            var membros = resultado.MemberNames.Any()
                ? resultado.MemberNames
                : [string.Empty];

            foreach (var membro in membros)
            {
                controller.ModelState.AddModelError(
                    membro,
                    resultado.ErrorMessage ?? "Campo inválido.");
            }
        }
    }

    // Sessão em memória para os testes do Login.
    private class SessaoDeTeste : ISession
    {
        private readonly Dictionary<string, byte[]> _valores = new();

        public bool IsAvailable => true;

        public string Id => "sessao-de-teste";

        public IEnumerable<string> Keys => _valores.Keys;

        public void Clear() => _valores.Clear();

        public Task CommitAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task LoadAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Remove(string key) => _valores.Remove(key);

        public void Set(string key, byte[] value) => _valores[key] = value;

        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value)
            => _valores.TryGetValue(key, out value);
    }
}