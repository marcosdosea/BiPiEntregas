
using AutoMapper;
using BipiEntregasWeb.Models;
using Core.Service;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Core;
using System.Text.Json;

namespace BipiEntregasWeb.Controllers
{
    public class PessoaController : Controller
    {
        private readonly IPessoaService _pessoaService;
        private readonly IMapper _mapper;

        public PessoaController(
            IPessoaService pessoaService,
            IMapper mapper)
        {
            _pessoaService = pessoaService;
            _mapper = mapper;
        }

        // ============================================
        // LISTAGEM DE PESSOAS - ADMINISTRADOR
        // ============================================

        [HttpGet]
        [Authorize(Policy = "Administrador")]
        public IActionResult Index()
        {
            var pessoas = _pessoaService.GetAll().ToList();

            var pessoasViewModel =
                _mapper.Map<List<PessoaViewModel>>(pessoas);

            return View(pessoasViewModel);
        }

        // ============================================
        // DETALHES DE PESSOA - ADMINISTRADOR
        // ============================================

        [HttpGet]
        [Authorize(Policy = "Administrador")]
        public IActionResult Details(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null)
            {
                return NotFound();
            }

            var pessoaViewModel =
                _mapper.Map<PessoaViewModel>(pessoa);

            return View(pessoaViewModel);
        }

        // ============================================
        // CADASTRO - PRIMEIRA ETAPA
        // ============================================

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Create()
        {
            var model = new CadastroPessoaViewModel();

            return View(model);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SairParaCadastro()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction(nameof(Create));
        }

        // ============================================
        // VALIDAÇÃO DO CADASTRO - PRIMEIRA ETAPA
        // ============================================

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(CadastroPessoaViewModel model)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction(nameof(Create));

            // Valida a data de nascimento.
            if (!model.DataNascimento.HasValue ||
                model.DataNascimento.Value.Date > DateTime.Today)
            {
                ModelState.AddModelError(
                    nameof(model.DataNascimento),
                    "Informe uma data de nascimento válida.");
            }

            // Apenas Solicitante ou Entregador.
            if (model.Papel != "S" && model.Papel != "E")
            {
                ModelState.AddModelError(
                    nameof(model.Papel),
                    "Selecione um perfil válido.");
            }

            // As demais validações são executadas pelo ViewModel.
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Objeto usado somente para gerar o hash da senha.
            // Ainda não será salvo no banco.
            var pessoaTemporaria = new Pessoa
            {
                Nome = model.Nome,
                Cpf = model.Cpf,
                Email = model.Email,
                Telefone = model.Telefone,
                DataNascimento = model.DataNascimento.GetValueOrDefault(),
                Papel = model.Papel,
                Status = "A"
            };

            var senhaHash = _pessoaService.GerarHashSenha(pessoaTemporaria, model.Senha);

            // Dados necessários para concluir o cadastro.
            // A senha original não é armazenada na sessão.
            var cadastroPendente = new CadastroPendenteViewModel
            {
                Nome = model.Nome,
                Cpf = model.Cpf,
                Email = model.Email,
                Telefone = model.Telefone,
                DataNascimento = model.DataNascimento.GetValueOrDefault(),
                Papel = model.Papel,
                SenhaHash = senhaHash
            };

            // Armazenamento temporário no servidor.
            HttpContext.Session.SetString(
                "CadastroPendente",
                JsonSerializer.Serialize(cadastroPendente)
            );

            // Abre a segunda etapa: endereço.
            return RedirectToAction(nameof(Endereco));
        }

        private CadastroPendenteViewModel? LerCadastroPendente()
        {
            var json = HttpContext.Session.GetString("CadastroPendente");
            return json is null ? null : JsonSerializer.Deserialize<CadastroPendenteViewModel>(json);
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Endereco()
        {
            if (User.Identity?.IsAuthenticated == true || LerCadastroPendente() is null)
                return RedirectToAction(nameof(Create));

            return View("~/Views/Solicitante/Create.cshtml", new CadastroEnderecoViewModel());
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Endereco(CadastroEnderecoViewModel model)
        {
            var cadastro = LerCadastroPendente();
            if (User.Identity?.IsAuthenticated == true || cadastro is null)
                return RedirectToAction(nameof(Create));

            const string paginaEndereco = "~/Views/Solicitante/Create.cshtml";
            if (!ModelState.IsValid)
                return View(paginaEndereco, model);

            var pessoa = new Pessoa
            {
                Nome = cadastro.Nome.Trim(),
                Cpf = cadastro.Cpf,
                Email = cadastro.Email.Trim().ToLowerInvariant(),
                Telefone = cadastro.Telefone,
                DataNascimento = cadastro.DataNascimento,
                SenhaHash = cadastro.SenhaHash,
                Cep = model.Cep,
                Cidade = model.Cidade.Trim(),
                Rua = model.Rua.Trim(),
                Numero = model.Numero.Trim(),
                Complemento = model.Complemento?.Trim(),
                Papel = "S",
                Status = "A"
            };

            try
            {
                pessoa.Id = _pessoaService.Create(pessoa);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty,
                    "Não foi possível concluir o cadastro. Se já possui conta, entre com seu e-mail.");
                return View(paginaEndereco, model);
            }

            await AutenticarSessao(pessoa, new[] { "S" });
            return cadastro.Papel == "E"
                ? RedirectToAction("ConcluirCadastro", "Entregador")
                : RedirectToAction("Inicio", "Solicitante");
        }

        // ============================================
        // EDIÇÃO - ADMINISTRADOR
        // ============================================

        [HttpGet]
        [Authorize(Policy = "Administrador")]
        public IActionResult Edit(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null)
            {
                return NotFound();
            }

            var pessoaViewModel =
                _mapper.Map<PessoaViewModel>(pessoa);

            return View(pessoaViewModel);
        }

        [HttpPost]
        [Authorize(Policy = "Administrador")]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(
            uint id,
            PessoaViewModel pessoaViewModel)
        {
            if (id != pessoaViewModel.Id)
            {
                return BadRequest();
            }

            // O status não é editado por este formulário.
            ModelState.Remove(nameof(PessoaViewModel.Status));

            if (!ModelState.IsValid)
            {
                return View(pessoaViewModel);
            }

            var pessoa = _pessoaService.Get(id);

            if (pessoa == null)
            {
                return NotFound();
            }

            // CPF e perfil não são alterados aqui.
            pessoa.Nome = pessoaViewModel.Nome;
            pessoa.Email = pessoaViewModel.Email;
            pessoa.Telefone = pessoaViewModel.Telefone;
            pessoa.DataNascimento = pessoaViewModel.DataNascimento;

            try
            {
                _pessoaService.Edit(pessoa);

                TempData["Mensagem"] =
                    "Dados alterados com sucesso!";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Não foi possível alterar a pessoa. " +
                    "Verifique se o e-mail já está cadastrado.");

                return View(pessoaViewModel);
            }
        }

        // ============================================
        // DESATIVAÇÃO - ADMINISTRADOR
        // ============================================

        [HttpGet]
        [Authorize(Policy = "Administrador")]
        public IActionResult Delete(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null)
            {
                return NotFound();
            }

            var pessoaViewModel =
                _mapper.Map<PessoaViewModel>(pessoa);

            return View(pessoaViewModel);
        }

        [HttpPost]
        [Authorize(Policy = "Administrador")]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(
            uint id,
            IFormCollection collection)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null)
            {
                return NotFound();
            }

            try
            {
                _pessoaService.Delete(id);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(ex.Message);
            }

            TempData["Mensagem"] =
                "Cadastro desativado com sucesso.";

            return RedirectToAction(nameof(Index));
        }

        // ============================================
        // LOGIN - GET
        // ============================================

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        // ============================================
        // CADASTRO GOOGLE - GET
        // ============================================

        [AllowAnonymous]
        [HttpGet]
        public IActionResult CadastroGoogle()
        {
            return View();
        }

        // ============================================
        // LOGIN - POST
        // ============================================

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string email,
            string senha)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(senha))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Informe o e-mail e a senha.");

                return View();
            }

            // A validação das credenciais
            // acontece no PessoaService.
            var pessoa = _pessoaService.Autenticar(email, senha);

            if (pessoa == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "E-mail ou senha inválidos, " +
                    "ou cadastro não autorizado.");

                return View();
            }

            // Busca os perfis ativos da pessoa.
            var perfisAtivos = pessoa.PessoaPerfis
                .Where(p => p.Status == "A")
                .Select(p => p.Papel)
                .Distinct()
                .ToList();

            if (perfisAtivos.Count == 0)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Nenhum perfil ativo disponível.");

                return View();
            }

            // Administradores acessam exclusivamente
            // a área administrativa.
            bool administrador = perfisAtivos.Contains("A");

            var perfisPermitidos = administrador
                ? new List<string> { "A" }
                : perfisAtivos
                    .Where(p => p == "S" || p == "E")
                    .ToList();

            if (perfisPermitidos.Count == 0)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Nenhum perfil autorizado disponível.");

                return View();
            }

            await AutenticarSessao(pessoa, perfisPermitidos);
            if (administrador)
                return RedirectToAction("Index", "Administrador");

            return perfisPermitidos.Contains("S")
                ? RedirectToAction("Inicio", "Solicitante")
                : RedirectToAction("Index", "Home");
        }

        private async Task AutenticarSessao(Pessoa pessoa, IReadOnlyCollection<string> perfisPermitidos)
        {
            // Criação das claims de autenticação.
            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    pessoa.Id.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    pessoa.Nome),

                new Claim(
                    ClaimTypes.Email,
                    pessoa.Email)
            };

            foreach (var perfil in perfisPermitidos)
            {
                var role = perfil switch
                {
                    "A" => "Administrador",
                    "S" => "Solicitante",
                    "E" => "Entregador",
                    _ => string.Empty
                };

                if (!string.IsNullOrEmpty(role))
                {
                    claims.Add(
                        new Claim(ClaimTypes.Role, role));
                }
            }

            // Criação da identidade autenticada.
            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            // Autenticação por cookie.
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = false
                });

            // Limpa informações de sessão anteriores.
            HttpContext.Session.Clear();

            var perfilInicial = perfisPermitidos.Contains("A")
                ? "A"
                : perfisPermitidos.Contains("S") ? "S" : "E";

            HttpContext.Session.SetInt32(
                "IdPessoa",
                checked((int)pessoa.Id));

            HttpContext.Session.SetString(
                "NomePessoa",
                pessoa.Nome);

            HttpContext.Session.SetString(
                "PerfilAtivo",
                perfilInicial);

        }
    }
}
