using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using AutoMapper;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BipiEntregasWeb.Controllers
{
    public class EntregadorController : Controller
    {
        private readonly IPessoaService _pessoaService;
        private readonly IMapper _mapper;
        private readonly ISolicitacaoEntregaService _solicitacaoEntregaService;

        public EntregadorController(
            IPessoaService pessoaService,
            IMapper mapper,
            ISolicitacaoEntregaService solicitacaoEntregaService)
        {
            _pessoaService = pessoaService;
            _mapper = mapper;
            _solicitacaoEntregaService = solicitacaoEntregaService;
        }

        // Compatibilidade com cadastros antigos e novos.
        private static bool PossuiPerfilEntregador(Pessoa pessoa)
        {
            return pessoa.Papel == "E" ||
                   pessoa.PessoaPerfis.Any(
                       perfil => perfil.Papel == "E");
        }

        // GET: Entregador/Index
        [Authorize(Roles = "Administrador")]
        public ActionResult Index()
        {
            var entregadores = _pessoaService.GetAll()
                .Where(PossuiPerfilEntregador)
                .ToList();

            var models =
                _mapper.Map<List<EntregadorViewModel>>(
                    entregadores);

            return View(models);
        }

        // GET: Entregador/Details/5
        [Authorize(Roles = "Administrador")]
        public ActionResult Details(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null ||
                !PossuiPerfilEntregador(pessoa))
            {
                return NotFound();
            }

            return View(
                _mapper.Map<EntregadorViewModel>(pessoa));
        }

        [HttpGet]
        [Authorize(Roles = "Entregador")]
        public ActionResult SolicitacoesDisponiveis()
        {
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }
            if (!User.IsInRole("Entregador") && HttpContext.Session.GetString("PerfilAtivo") != "E")
                return StatusCode(403);

            try
            {
                var solicitacoes = _solicitacaoEntregaService
                    .GetPendingForDelivery((uint)idPessoa.Value);

                var model = _mapper
                    .Map<List<SolicitacaoEntregaViewModel>>(solicitacoes);

                return View(model);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(403);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Entregador")]
        public ActionResult AceitarSolicitacao(uint id)
        {
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }
            if (!User.IsInRole("Entregador") && HttpContext.Session.GetString("PerfilAtivo") != "E")
                return StatusCode(403);

            if (id == 0)
            {
                return BadRequest();
            }

            try
            {
                _solicitacaoEntregaService.AcceptDeliveryRequest(
                    id,
                    (uint)idPessoa.Value);

                TempData["Mensagem"] =
                    "Solicitação aceita. A entrega está em andamento.";

                return RedirectToAction(nameof(SolicitacoesDisponiveis));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
            catch (ArgumentOutOfRangeException)
            {
                return BadRequest();
            }
            catch (InvalidOperationException ex)
            {
                TempData["Erro"] = ex.Message;
                return RedirectToAction(nameof(SolicitacoesDisponiveis));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Entregador")]
        public ActionResult RecusarSolicitacao(uint id)
        {
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }
            if (!User.IsInRole("Entregador") && HttpContext.Session.GetString("PerfilAtivo") != "E")
                return StatusCode(403);

            if (id == 0)
            {
                return BadRequest();
            }

            TempData["Mensagem"] =
                "Solicitação recusada. Ela continua pendente e disponível.";

            return RedirectToAction(nameof(SolicitacoesDisponiveis));
        }

        // GET: Entregador/Create
        // Cadastro começa pelo formulário de solicitante.
        public ActionResult Create()
        {
            return RedirectToAction(
                "Create", "Pessoa");
        }

        // POST: Entregador/Create
        // Mantido para compatibilidade.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<ActionResult> Create(
            EntregadorViewModel entregadorViewModel)
        {
            return Task.FromResult<ActionResult>(
                RedirectToAction("Create", "Pessoa"));
        }

        // GET: Entregador/ConcluirCadastro
        [HttpGet]
        [Authorize(Roles = "Solicitante")]
        public IActionResult ConcluirCadastro()
        {
            return View(new DocumentacaoEntregadorViewModel());
        }

        // POST: Entregador/ConcluirCadastro
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Solicitante")]
        public async Task<IActionResult> ConcluirCadastro(
            DocumentacaoEntregadorViewModel model)
        {
            if (!uint.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out uint idPessoa))
                return Forbid();

            const long tamanhoMaximo = 5 * 1024 * 1024;

            var arquivo = model.DocumentoVeiculo;

            if (arquivo == null || arquivo.Length == 0)
            {
                ModelState.AddModelError(
                    nameof(model.DocumentoVeiculo),
                    "Envie o documento do veículo.");
            }
            else
            {
                if (arquivo.Length > tamanhoMaximo)
                {
                    ModelState.AddModelError(
                        nameof(model.DocumentoVeiculo),
                        "O documento deve ter no máximo 5 MB.");
                }

                var extensao = Path.GetExtension(
                    arquivo.FileName).ToLowerInvariant();

                if (extensao != ".pdf" &&
                    extensao != ".jpg" &&
                    extensao != ".jpeg" &&
                    extensao != ".png")
                {
                    ModelState.AddModelError(
                        nameof(model.DocumentoVeiculo),
                        "Envie PDF, JPG ou PNG.");
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await using var memoria = new MemoryStream();

                await arquivo!.CopyToAsync(memoria);

                // Adiciona o perfil de entregador à pessoa.
                _pessoaService.SolicitarPerfilEntregador(
                    idPessoa,
                    model.Cnh,
                    model.Veiculo,
                    model.Placa,
                    memoria.ToArray());

                return RedirectToAction(
                    nameof(CadastroConcluido));
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(
                    string.Empty, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(
                    string.Empty, ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                ModelState.AddModelError(
                    string.Empty, ex.Message);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Não foi possível salvar o perfil de entregador.");
            }

            return View(model);
        }

        // GET: Entregador/CadastroConcluido
        [HttpGet]
        [Authorize(Roles = "Solicitante")]
        public IActionResult CadastroConcluido()
        {
            return View();
        }

        // GET: Entregador/ContaBancaria
        // Apenas pré-visualização da interface.
        // Não realiza gravação de dados bancários.
        [HttpGet]
        [Authorize(Roles = "Solicitante")]
        public IActionResult ContaBancaria()
        {
            return View();
        }

        // GET: Entregador/Edit/5
        [Authorize(Roles = "Administrador")]
        public ActionResult Edit(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null ||
                !PossuiPerfilEntregador(pessoa))
            {
                return NotFound();
            }

            return View(
                _mapper.Map<EntregadorViewModel>(pessoa));
        }

        // POST: Entregador/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Edit(
            uint id,
            EntregadorViewModel entregadorViewModel)
        {
            if (id != entregadorViewModel.Id)
            {
                return BadRequest();
            }

            ModelState.Remove(
                nameof(EntregadorViewModel.Status));

            // Documento é opcional na edição.
            ModelState.Remove(
                nameof(EntregadorViewModel.DocumentoVeiculo));

            if (!ModelState.IsValid)
            {
                return View(entregadorViewModel);
            }

            var pessoa = _pessoaService.Get(id);

            if (pessoa == null ||
                !PossuiPerfilEntregador(pessoa))
            {
                return NotFound();
            }

            pessoa.Nome = entregadorViewModel.Nome;
            pessoa.Cpf = entregadorViewModel.Cpf;
            pessoa.Email = entregadorViewModel.Email;
            pessoa.Telefone = entregadorViewModel.Telefone;

            pessoa.DataNascimento =
                entregadorViewModel.DataNascimento;

            pessoa.Cnh = entregadorViewModel.Cnh;
            pessoa.Veiculo = entregadorViewModel.Veiculo;
            pessoa.Placa = entregadorViewModel.Placa;

            var arquivo = entregadorViewModel.DocumentoVeiculo;

            if (arquivo != null && arquivo.Length > 0)
            {
                if (arquivo.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        nameof(entregadorViewModel.DocumentoVeiculo),
                        "O documento deve ter no máximo 5 MB.");

                    return View(entregadorViewModel);
                }

                var extensao = Path.GetExtension(
                    arquivo.FileName).ToLowerInvariant();

                if (extensao != ".pdf" &&
                    extensao != ".jpg" &&
                    extensao != ".jpeg" &&
                    extensao != ".png")
                {
                    ModelState.AddModelError(
                        nameof(entregadorViewModel.DocumentoVeiculo),
                        "Envie PDF, JPG ou PNG.");

                    return View(entregadorViewModel);
                }

                await using var memoria = new MemoryStream();

                await arquivo.CopyToAsync(memoria);

                pessoa.DocumentoVeiculo = memoria.ToArray();
            }

            _pessoaService.Edit(pessoa);

            return RedirectToAction(nameof(Index));
        }

        // GET: Entregador/Delete/5
        [Authorize(Roles = "Administrador")]
        public ActionResult Delete(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null ||
                !PossuiPerfilEntregador(pessoa))
            {
                return NotFound();
            }

            return View(
                _mapper.Map<EntregadorViewModel>(pessoa));
        }

        // POST: Entregador/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public ActionResult Delete(
            uint id,
            IFormCollection collection)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null ||
                !PossuiPerfilEntregador(pessoa))
            {
                return NotFound();
            }

            // Evita desativar a pessoa inteira
            // quando possui os perfis S + E.
            if (pessoa.Papel == "S")
            {
                return Conflict(
                    "A desativação isolada do perfil de entregador ainda precisa ser implementada.");
            }

            try
            {
                _pessoaService.Delete(id);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(ex.Message);
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
