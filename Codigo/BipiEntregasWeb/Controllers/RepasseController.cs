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
    // Consultar ganhos e pedir repasse (entregador)
    [Authorize(Roles = "Entregador")]
    public class RepasseController : Controller
    {
        private readonly IRepasseService _repasseService;
        private readonly IMapper _mapper;

        public RepasseController(
            IRepasseService repasseService,
            IMapper mapper)
        {
            _repasseService = repasseService;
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

        // GET: Repasse/Ganhos
        [HttpGet]
        public ActionResult Ganhos(DateTime? dataInicio, DateTime? dataFim)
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
                var resumo = _repasseService.ConsultarGanhos(
                    idEntregador.Value, dataInicio, dataFim);

                model.Entregas = _mapper.Map<List<SolicitacaoEntregaViewModel>>(resumo.Entregas);
                model.TotalPeriodo = resumo.TotalPeriodo;
                model.TotalGanho = resumo.TotalGanho;
                model.TotalRepassado = resumo.TotalRepassado;
                model.SaldoDisponivel = resumo.SaldoDisponivel;
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(403);
            }

            model.Repasses = _mapper.Map<List<RepasseViewModel>>(
                _repasseService.GetRepasses(idEntregador.Value));

            model.Contas = _mapper.Map<List<DadosBancarioViewModel>>(
                _repasseService.GetContasBancarias(idEntregador.Value));

            return View(model);
        }

        // GET: Repasse/Solicitar
        [HttpGet]
        public ActionResult Solicitar()
        {
            var idEntregador = ObterIdEntregador(out var resultado);

            if (idEntregador == null)
            {
                return resultado!;
            }

            try
            {
                var model = new SolicitarRepasseViewModel();

                if (!PreencherSolicitacao(model, idEntregador.Value))
                {
                    TempData["Erro"] = "Cadastre uma conta bancária antes de pedir o repasse.";
                    return RedirectToAction(nameof(CadastrarConta));
                }

                return View(model);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(403);
            }
        }

        // POST: Repasse/Solicitar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Solicitar(SolicitarRepasseViewModel model)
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
                    _repasseService.SolicitarRepasse(
                        idEntregador.Value,
                        model.IdDadosBancario,
                        model.Valor);

                    TempData["Mensagem"] = "Repasse solicitado com sucesso.";

                    return RedirectToAction(nameof(Ganhos));
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError(nameof(model.Valor), ex.Message);
                }
                catch (KeyNotFoundException ex)
                {
                    ModelState.AddModelError(nameof(model.IdDadosBancario), ex.Message);
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            try
            {
                PreencherSolicitacao(model, idEntregador.Value);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(403);
            }

            return View(model);
        }

        // GET: Repasse/CadastrarConta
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

        // POST: Repasse/CadastrarConta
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

                    _repasseService.CadastrarContaBancaria(dadosBancario);

                    TempData["Mensagem"] = "Conta bancária cadastrada.";

                    return RedirectToAction(nameof(Solicitar));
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

        // Preenche saldo e contas. Retorna false quando o entregador não tem conta.
        private bool PreencherSolicitacao(SolicitarRepasseViewModel model, uint idEntregador)
        {
            model.SaldoDisponivel = _repasseService.GetSaldoDisponivel(idEntregador);

            var contas = _repasseService.GetContasBancarias(idEntregador).ToList();

            model.Contas = contas
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = (c.IdBancoNavigation?.Nome ?? "Banco") +
                           " - Ag. " + c.Agencia.Trim() +
                           " / Conta " + c.Conta +
                           (c.TipoConta == "P" ? " (poupança)" : " (corrente)"),
                    Selected = c.Id == model.IdDadosBancario
                })
                .ToList();

            return contas.Count > 0;
        }

        private void PreencherBancos(DadosBancarioViewModel model)
        {
            model.Bancos = _repasseService.GetBancos()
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
