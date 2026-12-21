
using AutoMapper;
using BipiEntregasWeb.Models;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BipiEntregasWeb.Controllers
{
    public class HistoricoController : Controller
    {
        private readonly ISolicitacaoEntregaService _solicitacaoEntregaService;
        private readonly IMapper _mapper;

        public HistoricoController(
            ISolicitacaoEntregaService solicitacaoEntregaService,
            IMapper mapper)
        {
            _solicitacaoEntregaService = solicitacaoEntregaService;
            _mapper = mapper;
        }


        // CSU06 - Consultar histórico de entregas
        // GET: Historico/Index
        [HttpGet]
        public ActionResult Index(
            DateTime? dataInicio,
            DateTime? dataFim,
            string? status)
        {
            // Identifica o usuário autenticado.
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }

            // Obtém o perfil ativo na sessão.
            var perfil = HttpContext.Session.GetString("PerfilAtivo");

            if (perfil != "S" && perfil != "E")
            {
                return StatusCode(403);
            }

            try
            {
                // Consulta o histórico pelo Service.
                var historico = _solicitacaoEntregaService.GetHistory(
                    (uint)idPessoa.Value,
                    perfil,
                    dataInicio,
                    dataFim,
                    status);

                // Converte as entidades para ViewModels.
                var model = _mapper.Map<
                    List<SolicitacaoEntregaViewModel>>(historico);

                return View(model);
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);

                return View(
                    new List<SolicitacaoEntregaViewModel>());
            }
        }


        // CSU06 - Consultar detalhes de uma entrega
        // GET: Historico/Details/5
        [HttpGet]
        public ActionResult Details(uint id)
        {
            // Identifica o usuário autenticado.
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }

            // Obtém o perfil ativo na sessão.
            var perfil = HttpContext.Session.GetString("PerfilAtivo");

            if (perfil != "S" && perfil != "E")
            {
                return StatusCode(403);
            }

            // Verifica se o identificador é válido.
            if (id == 0)
            {
                return BadRequest();
            }

            // Consulta os detalhes da entrega.
            // O Service restringe o acesso ao usuário e perfil.
            var entrega = _solicitacaoEntregaService.GetHistoryDetails(
                id,
                (uint)idPessoa.Value,
                perfil);

            if (entrega == null)
            {
                return NotFound();
            }

            // Converte a entidade para ViewModel.
            var model = _mapper.Map<
                SolicitacaoEntregaViewModel>(entrega);

            return View(model);
        }


        // Gerar comprovante de entrega para impressão
        // GET: Historico/Comprovante/5
        // Reutiliza GetHistoryDetails: o usuário só acessa
        // comprovantes das próprias entregas.
        [HttpGet]
        public ActionResult Comprovante(uint id)
        {
            // Identifica o usuário autenticado.
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }

            // Obtém o perfil ativo na sessão.
            var perfil = HttpContext.Session.GetString("PerfilAtivo");

            if (perfil != "S" && perfil != "E")
            {
                return StatusCode(403);
            }

            // Verifica se o identificador é válido.
            if (id == 0)
            {
                return BadRequest();
            }

            // Consulta a entrega restringindo ao usuário e perfil.
            var entrega = _solicitacaoEntregaService.GetHistoryDetails(
                id,
                (uint)idPessoa.Value,
                perfil);

            if (entrega == null)
            {
                return NotFound();
            }

            var model = _mapper.Map<
                SolicitacaoEntregaViewModel>(entrega);

            // Data e hora em que o comprovante foi gerado.
            ViewData["DataEmissao"] = DateTime.Now;

            return View(model);
        }
    }
}
