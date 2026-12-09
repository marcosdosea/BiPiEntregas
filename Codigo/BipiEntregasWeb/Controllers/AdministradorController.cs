using BipiEntregasWeb.Models;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BipiEntregasWeb.Controllers
{
    [Authorize(Policy = "Administrador")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdministradorController : Controller
    {
        private readonly IPessoaService _pessoaService;

        public AdministradorController(IPessoaService pessoaService)
        {
            _pessoaService = pessoaService;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var model = new AdministradorDashboardViewModel
            {
                CadastrosPendentes = _pessoaService
                    .GetPendingDeliveryRegistrations()
                    .Count()
            };

            return View(model);
        }

        [HttpGet]
        public IActionResult Pessoas(string? busca, string? papel, string? status = "A")
        {
            return View(new PessoasAdministrativasViewModel(
                busca, papel, status, _pessoaService.ListarAdministrativo(busca, papel, status)));
        }

        [HttpGet]
        public IActionResult Documentos(uint id)
        {
            var documentos = _pessoaService.ConsultarDocumentos(id);
            return documentos is null ? NotFound() : View(new DocumentosAdministrativosViewModel(id, documentos));
        }

        [HttpGet]
        public IActionResult Arquivo(uint id, string tipo)
        {
            var arquivo = _pessoaService.ObterArquivo(id, tipo);
            if (arquivo is not { Length: > 0 })
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            var dados = arquivo.AsSpan();
            var extensao = dados.StartsWith("%PDF-"u8) ? ".pdf"
                : dados.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }) ? ".jpg"
                : dados.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) ? ".png"
                : ".bin";
            return File(arquivo, "application/octet-stream", $"documento-{id}{extensao}");
        }

        [HttpGet]
        public IActionResult AlterarStatus(uint id)
        {
            var pessoa = _pessoaService.Get(id);
            return pessoa is null ? NotFound() : View(new AlterarStatusPessoaViewModel(
                pessoa.Id, pessoa.Nome, pessoa.Status != "A"));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AlterarStatus(uint id, bool? ativo)
        {
            if (!ModelState.IsValid || ativo is null)
                return BadRequest();

            try
            {
                var resultado = _pessoaService.AlterarStatus(id, ativo.Value);
                if (resultado == AlteracaoStatusPessoa.PessoaNaoEncontrada)
                    return NotFound();

                if (resultado == AlteracaoStatusPessoa.UltimoAdministrador)
                    TempData["Erro"] = "O último administrador ativo não pode ser desativado.";
                else
                    TempData["Sucesso"] = ativo.Value ? "Conta ativada." : "Conta desativada.";
            }
            catch (DbUpdateException)
            {
                TempData["Erro"] = "Não foi possível alterar a conta. Atualize a lista e tente novamente.";
            }

            return RedirectToAction(nameof(Pessoas), new { status = "todos" });
        }

        [HttpGet]
        public IActionResult Configuracoes()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Sair()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Pessoa");
        }

        [HttpGet]
        public IActionResult CadastrosPendentes()
        {
            var cadastros = _pessoaService
                .GetPendingDeliveryRegistrations()
                .Select(pessoa => new CadastrosPendentesViewModel
                {
                    Id = pessoa.Id,
                    Nome = pessoa.Nome,
                    Cpf = pessoa.Cpf,
                    Email = pessoa.Email,
                    Veiculo = pessoa.Veiculo,
                    Placa = pessoa.Placa,
                    Cnh = pessoa.Cnh,
                    PossuiDocumentoVeiculo =
                        pessoa.DocumentoVeiculo is { Length: > 0 }
                })
                .ToList();

            return View(cadastros);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Aprovar(uint id)
        {
            try
            {
                _pessoaService.ApproveRegistration(id);
                TempData["Sucesso"] = "Cadastro aprovado.";
            }
            catch (KeyNotFoundException ex)
            {
                TempData["Erro"] = ex.Message;
            }
            catch (InvalidOperationException ex)
            {
                TempData["Erro"] = ex.Message;
            }

            return RedirectToAction(nameof(CadastrosPendentes));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Rejeitar(
            uint id,
            RejeitarCadastroViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Erro"] =
                    "Informe um motivo válido para a rejeição.";

                return RedirectToAction(nameof(CadastrosPendentes));
            }

            try
            {
                _pessoaService.RejectRegistration(id, model.Motivo);
                TempData["Sucesso"] = "Cadastro rejeitado.";
            }
            catch (KeyNotFoundException ex)
            {
                TempData["Erro"] = ex.Message;
            }
            catch (InvalidOperationException ex)
            {
                TempData["Erro"] = ex.Message;
            }
            catch (ArgumentException ex)
            {
                TempData["Erro"] = ex.Message;
            }

            return RedirectToAction(nameof(CadastrosPendentes));
        }
    }
}
