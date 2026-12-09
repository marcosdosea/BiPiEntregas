
using System;
using System.Linq;
using AutoMapper;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace BipiEntregasWeb.Controllers
{
    public class SolicitanteController : Controller
    {
        private readonly IPessoaService _pessoaService;
        private readonly IMapper _mapper;

        public SolicitanteController(
            IPessoaService pessoaService,
            IMapper mapper)
        {
            _pessoaService = pessoaService;
            _mapper = mapper;
        }

        // GET: Solicitante/Index
        [Authorize(Policy = "Administrador")]
        public ActionResult Index()
        {
            var solicitantes = _pessoaService.GetAll()
                .Where(p => p.Papel == "S")
                .ToList();

            var solicitantesViewModel =
                _mapper.Map<List<SolicitanteViewModel>>(solicitantes);

            return View(solicitantesViewModel);
        }

        // GET: Solicitante/Details/5
        [Authorize(Policy = "Administrador")]
        public ActionResult Details(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null || pessoa.Papel != "S")
            {
                return NotFound();
            }

            var solicitanteViewModel =
                _mapper.Map<SolicitanteViewModel>(pessoa);

            return View(solicitanteViewModel);
        }

        [Authorize(Roles = "Solicitante")]
        [HttpGet]
        public IActionResult Inicio()
        {
            return View();
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Create()
        {
            return RedirectToAction("Endereco", "Pessoa");
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(SolicitanteViewModel solicitanteViewModel)
        {
            return RedirectToAction("Endereco", "Pessoa");
        }

        // GET: Solicitante/Edit/5
        [Authorize(Policy = "Administrador")]
        public ActionResult Edit(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null || pessoa.Papel != "S")
            {
                return NotFound();
            }

            var solicitanteViewModel =
                _mapper.Map<SolicitanteViewModel>(pessoa);

            return View(solicitanteViewModel);
        }

        // POST: Solicitante/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Administrador")]
        public ActionResult Edit(
            uint id,
            SolicitanteViewModel solicitanteViewModel)
        {
            if (id != solicitanteViewModel.Id)
            {
                return BadRequest();
            }

            ModelState.Remove(nameof(SolicitanteViewModel.Status));

            if (!ModelState.IsValid)
            {
                return View(solicitanteViewModel);
            }

            var pessoa = _pessoaService.Get(id);

            if (pessoa == null || pessoa.Papel != "S")
            {
                return NotFound();
            }

            pessoa.Nome = solicitanteViewModel.Nome;
            pessoa.Email = solicitanteViewModel.Email;
            pessoa.Telefone = solicitanteViewModel.Telefone;
            pessoa.DataNascimento = solicitanteViewModel.DataNascimento;
            pessoa.Cep = solicitanteViewModel.Cep;
            pessoa.Cidade = solicitanteViewModel.Cidade;
            pessoa.Rua = solicitanteViewModel.Rua;
            pessoa.Numero = solicitanteViewModel.Numero;
            pessoa.Complemento = solicitanteViewModel.Complemento;

            _pessoaService.Edit(pessoa);

            return RedirectToAction(nameof(Index));
        }

        // GET: Solicitante/Delete/5
        [Authorize(Policy = "Administrador")]
        public ActionResult Delete(uint id)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null || pessoa.Papel != "S")
            {
                return NotFound();
            }

            var solicitanteViewModel =
                _mapper.Map<SolicitanteViewModel>(pessoa);

            return View(solicitanteViewModel);
        }


        // POST: Solicitante/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Administrador")]
        public ActionResult Delete(uint id, IFormCollection collection)
        {
            var pessoa = _pessoaService.Get(id);

            if (pessoa == null || pessoa.Papel != "S")
            {
                return NotFound();
            }

            // Desativação lógica do solicitante.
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
