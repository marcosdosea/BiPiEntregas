using AutoMapper;
using BipiEntregasWeb.Models;
using Core;
using Core.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BipiEntregasWeb.Controllers
{
    // Consultar ganhos do entregador
    [Authorize(Roles = "Entregador")]
    public class GanhosController : Controller
    {
        private readonly IGanhosService _ganhosService;
        private readonly IMapper _mapper;

        public GanhosController(
            IGanhosService ganhosService,
            IMapper mapper)
        {
            _ganhosService = ganhosService;
            _mapper = mapper;
        }

        // Identifica o entregador autenticado pela sessão.
        // Retorna null quando não há sessão ou o perfil ativo não é de entregador.
        private uint? ObterIdEntregador(out ActionResult? resultado)
        {
            resultado = null;

            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                resultado = RedirectToAction("Login", "Pessoa");
                return null;
            }

            if (!User.IsInRole("Entregador") &&
                HttpContext.Session.GetString("PerfilAtivo") != "E")
            {
                resultado = StatusCode(403);
                return null;
            }

            return (uint)idPessoa.Value;
        }

        // GET: Ganhos/Index
        [HttpGet]
        public ActionResult Index(DateTime? dataInicio, DateTime? dataFim)
        {
            var idEntregador = ObterIdEntregador(out var resultado);

            if (idEntregador == null)
            {
                return resultado!;
            }

            var model = new GanhosViewModel
            {
                DataInicio = dataInicio,
                DataFim = dataFim
            };

            try
            {
                var resumo = _ganhosService.ConsultarGanhos(
                    idEntregador.Value, dataInicio, dataFim);

                model.Entregas = _mapper.Map<List<SolicitacaoEntregaViewModel>>(resumo.Entregas);
                model.TotalPeriodo = resumo.TotalPeriodo;
                model.TotalGanho = resumo.TotalGanho;
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(403);
            }

            model.Contas = _mapper.Map<List<DadosBancarioViewModel>>(
                _ganhosService.GetContasBancarias(idEntregador.Value));

            return View(model);
        }

        // GET: Ganhos/CadastrarConta
        [HttpGet]
        public ActionResult CadastrarConta()
        {
            var idEntregador = ObterIdEntregador(out var resultado);

            if (idEntregador == null)
            {
                return resultado!;
            }

            var model = new DadosBancarioViewModel();
            PreencherBancos(model);

            return View(model);
        }

        // POST: Ganhos/CadastrarConta
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CadastrarConta(DadosBancarioViewModel model)
        {
            var idEntregador = ObterIdEntregador(out var resultado);

            if (idEntregador == null)
            {
                return resultado!;
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var dadosBancario = _mapper.Map<Dadosbancario>(model);
                    dadosBancario.IdPessoa = idEntregador.Value;

                    _ganhosService.CadastrarContaBancaria(dadosBancario);

                    TempData["Mensagem"] = "Conta bancária cadastrada.";

                    return RedirectToAction(nameof(Index));
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
                catch (KeyNotFoundException ex)
                {
                    ModelState.AddModelError(nameof(model.IdBanco), ex.Message);
                }
                catch (InvalidOperationException)
                {
                    return StatusCode(403);
                }
            }

            PreencherBancos(model);

            return View(model);
        }

        private void PreencherBancos(DadosBancarioViewModel model)
        {
            model.Bancos = _ganhosService.GetBancos()
                .Select(b => new SelectListItem
                {
                    Value = b.Id.ToString(),
                    Text = b.Nome,
                    Selected = b.Id == model.IdBanco
                })
                .ToList();
        }
    }
}
