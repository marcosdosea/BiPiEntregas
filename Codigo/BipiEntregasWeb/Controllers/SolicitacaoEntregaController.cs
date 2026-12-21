
using AutoMapper;
using BipiEntregasWeb.Models;
using Core.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using Core;

namespace BipiEntregasWeb.Controllers
{
    public class SolicitacaoEntregaController : Controller
    {
        // Controller utiliza os métodos do SolicitacaoEntregaService
        // para consultar, cadastrar, editar e cancelar solicitações.
        // Status, data de criação e frete são definidos pelo Service.

        private readonly ISolicitacaoEntregaService _solicitacaoEntregaService;
        private readonly IMapper _mapper;

        public SolicitacaoEntregaController(
            ISolicitacaoEntregaService solicitacaoEntregaService,
            IMapper mapper)
        {
            _solicitacaoEntregaService = solicitacaoEntregaService;
            _mapper = mapper;
        }

        // GET: SolicitacaoEntregaController
        public ActionResult Index()
        {
            var solicitacoes = _solicitacaoEntregaService.GetAll();

            var solicitacoesViewModel =
                _mapper.Map<List<SolicitacaoEntregaViewModel>>(solicitacoes);

            return View(solicitacoesViewModel);
        }

        // GET: SolicitacaoEntregaController/Details/5
        public ActionResult Details(uint id)
        {
            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            var solicitacaoEntregaViewModel =
                _mapper.Map<SolicitacaoEntregaViewModel>(solicitacaoEntrega);

            return View(solicitacaoEntregaViewModel);
        }

        // ==========================================
        // CSU01 - CRIAR SOLICITAÇÃO DE ENTREGA
        // GET
        // ==========================================

        // idRepetir (opcional): código de uma entrega anterior do
        // solicitante, usada para preencher o formulário novamente.
        [HttpGet]
        [Authorize(Roles = "Solicitante")]
        public ActionResult Create(uint? idRepetir = null)
        {
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }

            if (HttpContext.Session.GetString("PerfilAtivo") != "S")
            {
                return StatusCode(403);
            }

            // Confere se o ID da sessão corresponde
            // à identidade autenticada por cookie.
            if (!uint.TryParse(
                    User.FindFirstValue(ClaimTypes.NameIdentifier),
                    out uint idAutenticado) ||
                idAutenticado != (uint)idPessoa.Value)
            {
                return StatusCode(403);
            }

            var solicitacaoEntregaViewModel =
                new SolicitacaoEntregaViewModel();

            // Solicitar novamente: copia endereços e descrição do item
            // de uma entrega anterior do próprio solicitante.
            // O frete é calculado novamente pela cotação.
            if (idRepetir is > 0)
            {
                var entregaAnterior = _solicitacaoEntregaService
                    .GetByIdAndSolicitante(idRepetir.Value, idAutenticado);

                if (entregaAnterior != null)
                {
                    PreencherComEntregaAnterior(
                        solicitacaoEntregaViewModel,
                        entregaAnterior);

                    ViewData["IdRepetido"] = entregaAnterior.Id;
                }
            }

            return View(solicitacaoEntregaViewModel);
        }

        // Copia para o formulário apenas os dados que o solicitante
        // reaproveita: endereços de origem e destino e descrição do item.
        // Código, status, datas e valor do frete não são copiados.
        private static void PreencherComEntregaAnterior(
            SolicitacaoEntregaViewModel viewModel,
            Solicitacaoentrega entregaAnterior)
        {
            viewModel.RuaOrigem = entregaAnterior.RuaOrigem;
            viewModel.NumeroOrigem = entregaAnterior.NumeroOrigem;
            viewModel.BairroOrigem = entregaAnterior.BairroOrigem;
            viewModel.CidadeOrigem = entregaAnterior.CidadeOrigem;
            viewModel.CepOrigem = entregaAnterior.CepOrigem;

            viewModel.RuaDestino = entregaAnterior.RuaDestino;
            viewModel.NumeroDestino = entregaAnterior.NumeroDestino;
            viewModel.BairroDestino = entregaAnterior.BairroDestino;
            viewModel.CidadeDestino = entregaAnterior.CidadeDestino;
            viewModel.CepDestino = entregaAnterior.CepDestino;

            viewModel.DescricaoItem = entregaAnterior.DescricaoItem;
        }

        // ==========================================
        // CSU01 - CRIAR SOLICITAÇÃO DE ENTREGA
        // POST
        // ==========================================

        [HttpPost]
        [Authorize(Roles = "Solicitante")]
        [ValidateAntiForgeryToken]
        public IActionResult Create(
            ConfirmacaoEntregaViewModel dados,
            [FromServices] IMemoryCache cotacoes)
        {
            if (HttpContext.Session.GetString("PerfilAtivo") != "S" ||
                !uint.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idSolicitante) ||
                HttpContext.Session.GetInt32("IdPessoa") is not int idSessao ||
                idSessao <= 0 || (uint)idSessao != idSolicitante)
            {
                return StatusCode(403, new { mensagem = "Entre novamente como solicitante." });
            }

            if (!ModelState.IsValid)
                return BadRequest(new { mensagem = "Confira os endereços, a embalagem e a forma de pagamento." });

            if (!cotacoes.TryGetValue<CotacaoValidada>(dados.CodigoCotacao, out var cotacao) ||
                cotacao is null || cotacao.IdSolicitante != idSolicitante ||
                cotacao.Dados != dados.DadosCotados())
            {
                return Conflict(new { mensagem = "A cotação venceu ou os dados mudaram. Calcule a rota novamente." });
            }

            // Uma cotação confirma uma única solicitação, inclusive em envios simultâneos.
            lock (cotacao)
            {
                if (cotacao.IdSolicitacao.HasValue)
                    return Json(new { destino = Url.Action(nameof(Acompanhar)) });

                var solicitacao = new Solicitacaoentrega
                {
                    IdSolicitante = idSolicitante,
                    RuaOrigem = dados.RuaOrigem.Trim(),
                    NumeroOrigem = dados.NumeroOrigem.Trim(),
                    BairroOrigem = dados.BairroOrigem.Trim(),
                    CidadeOrigem = dados.CidadeOrigem.Trim(),
                    CepOrigem = dados.CepOrigem,
                    RuaDestino = dados.RuaDestino.Trim(),
                    NumeroDestino = dados.NumeroDestino.Trim(),
                    BairroDestino = dados.BairroDestino.Trim(),
                    CidadeDestino = dados.CidadeDestino.Trim(),
                    CepDestino = dados.CepDestino,
                    DescricaoItem = dados.DescricaoItem.Trim(),
                    Dimensoes = dados.TamanhoAproximado,
                    // O esquema exige peso numérico. Registra o limite superior
                    // da faixa ou o primeiro centésimo acima de 30 kg.
                    Peso = dados.FaixaPeso switch
                    {
                        "ate1" => 1m,
                        "1a5" => 5m,
                        "5a15" => 15m,
                        "15a30" => 30m,
                        "acima30" => 30.01m,
                        _ => throw new ArgumentException("Faixa de peso inválida.")
                    }
                };

                try
                {
                    cotacao.IdSolicitacao = _solicitacaoEntregaService.Confirmar(
                        solicitacao, cotacao.Rota, cotacao.Valor, dados.MetodoPagamento);
                    return Json(new { destino = Url.Action(nameof(Acompanhar)) });
                }
                catch (InvalidOperationException ex)
                {
                    return Conflict(new { mensagem = ex.Message });
                }
                catch (DbUpdateException)
                {
                    return StatusCode(503, new { mensagem = "Não foi possível gravar a solicitação. Tente novamente." });
                }
            }
        }


        // GET: SolicitacaoEntregaController/Edit/5
        public ActionResult Edit(uint id)
        {
            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            var solicitacaoEntregaViewModel =
                _mapper.Map<SolicitacaoEntregaViewModel>(solicitacaoEntrega);

            return View(solicitacaoEntregaViewModel);
        }

        // POST: SolicitacaoEntregaController/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(
            uint id,
            SolicitacaoEntregaViewModel solicitacaoEntregaViewModel)
        {
            if (id != solicitacaoEntregaViewModel.Id)
            {
                return BadRequest();
            }

            // O status não é editado pelo formulário.
            ModelState.Remove(
                nameof(SolicitacaoEntregaViewModel.Status));

            if (!ModelState.IsValid)
            {
                return View(solicitacaoEntregaViewModel);
            }

            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            // O solicitante não é alterado na edição.
            solicitacaoEntrega.RuaOrigem =
                solicitacaoEntregaViewModel.RuaOrigem;

            solicitacaoEntrega.NumeroOrigem =
                solicitacaoEntregaViewModel.NumeroOrigem;

            solicitacaoEntrega.BairroOrigem =
                solicitacaoEntregaViewModel.BairroOrigem;

            solicitacaoEntrega.CidadeOrigem =
                solicitacaoEntregaViewModel.CidadeOrigem;

            solicitacaoEntrega.CepOrigem =
                solicitacaoEntregaViewModel.CepOrigem;

            solicitacaoEntrega.RuaDestino =
                solicitacaoEntregaViewModel.RuaDestino;

            solicitacaoEntrega.NumeroDestino =
                solicitacaoEntregaViewModel.NumeroDestino;

            solicitacaoEntrega.BairroDestino =
                solicitacaoEntregaViewModel.BairroDestino;

            solicitacaoEntrega.CidadeDestino =
                solicitacaoEntregaViewModel.CidadeDestino;

            solicitacaoEntrega.CepDestino =
                solicitacaoEntregaViewModel.CepDestino;

            solicitacaoEntrega.DescricaoItem =
                solicitacaoEntregaViewModel.DescricaoItem;

            solicitacaoEntrega.Peso =
                solicitacaoEntregaViewModel.Peso;

            solicitacaoEntrega.Dimensoes =
                solicitacaoEntregaViewModel.Dimensoes;

            try
            {
                // Só é permitido enquanto a solicitação
                // aguarda entregador.
                _solicitacaoEntregaService.Edit(solicitacaoEntrega);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);

                return View(solicitacaoEntregaViewModel);
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: SolicitacaoEntregaController/Delete/5
        public ActionResult Delete(uint id)
        {
            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            var solicitacaoEntregaViewModel =
                _mapper.Map<SolicitacaoEntregaViewModel>(solicitacaoEntrega);

            return View(solicitacaoEntregaViewModel);
        }

        // POST: SolicitacaoEntregaController/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(
            uint id,
            IFormCollection collection)
        {
            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            try
            {
                // Cancelamento lógico:
                // altera Status para "CANCELADA".
                _solicitacaoEntregaService.Delete(id);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);

                var solicitacaoEntregaViewModel =
                    _mapper.Map<SolicitacaoEntregaViewModel>(
                        solicitacaoEntrega);

                return View(solicitacaoEntregaViewModel);
            }

            return RedirectToAction(nameof(Index));
        }

        // ==========================================
        // CSU05 - ACOMPANHAR ENTREGA
        // ==========================================

        // Status aceitos pelo filtro da tela Acompanhar.
        private static readonly string[] STATUS_FILTRO_ACOMPANHAR =
        {
            "PENDENTE",
            "EM_ANDAMENTO",
            "CONCLUIDA",
            "CANCELADA"
        };

        // Lista as entregas do solicitante.
        // Permite filtrar por status e buscar pelo código BIP
        // ou pela cidade de destino. Sem parâmetros, lista todas.
        [HttpGet]
        public ActionResult Acompanhar(string? status = null, string? busca = null)
        {
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }

            if (HttpContext.Session.GetString("PerfilAtivo") != "S")
            {
                return StatusCode(403);
            }

            var solicitacoes = _solicitacaoEntregaService
                .GetBySolicitante((uint)idPessoa.Value)
                .ToList();

            // Status desconhecido é ignorado e a listagem mostra todos.
            var statusFiltro = status?.Trim().ToUpperInvariant();

            if (!STATUS_FILTRO_ACOMPANHAR.Contains(statusFiltro))
            {
                statusFiltro = null;
            }

            var termoBusca = string.IsNullOrWhiteSpace(busca)
                ? null
                : busca.Trim();

            var filtradas = FiltrarAcompanhamento(
                solicitacoes,
                statusFiltro,
                termoBusca);

            // Os indicadores consideram todos os pedidos do solicitante,
            // independentemente do filtro aplicado.
            ViewData["TotalPedidos"] = solicitacoes.Count;
            ViewData["TotalEmRota"] = solicitacoes.Count(s => s.Status == "EM_ANDAMENTO");
            ViewData["TotalEntregues"] = solicitacoes.Count(s => s.Status == "CONCLUIDA");
            ViewData["StatusFiltro"] = statusFiltro;
            ViewData["Busca"] = termoBusca;

            var model = _mapper
                .Map<List<SolicitacaoEntregaViewModel>>(filtradas);

            return View(
                "~/Views/AcompanharEntrega/Acompanhar.cshtml",
                model);
        }

        // Aplica o filtro por status e a busca por código BIP
        // ou cidade de destino sobre as entregas do solicitante.
        private static List<Solicitacaoentrega> FiltrarAcompanhamento(
            IEnumerable<Solicitacaoentrega> solicitacoes,
            string? status,
            string? busca)
        {
            var consulta = solicitacoes;

            if (status != null)
            {
                consulta = consulta.Where(s => s.Status == status);
            }

            if (busca != null)
            {
                // Aceita "BIP-15", "bip15" ou apenas "15".
                var codigo = busca.ToUpperInvariant().StartsWith("BIP")
                    ? busca[3..].TrimStart('-', ' ')
                    : busca;

                var buscaPorCodigo = uint.TryParse(codigo, out var id);

                consulta = consulta.Where(s =>
                    (buscaPorCodigo && s.Id == id) ||
                    (s.CidadeDestino != null &&
                     s.CidadeDestino.Contains(
                         busca,
                         StringComparison.OrdinalIgnoreCase)));
            }

            return consulta.ToList();
        }

        // CSU05 - Consultar detalhes de uma entrega
        [HttpGet]
        public ActionResult AcompanharDetalhes(uint id)
        {
            var idPessoa = HttpContext.Session.GetInt32("IdPessoa");

            if (idPessoa == null || idPessoa <= 0)
            {
                return RedirectToAction("Login", "Pessoa");
            }

            if (HttpContext.Session.GetString("PerfilAtivo") != "S")
            {
                return StatusCode(403);
            }

            if (id == 0)
            {
                return BadRequest();
            }

            var solicitacao = _solicitacaoEntregaService
                .GetByIdAndSolicitante(
                    id,
                    (uint)idPessoa.Value);

            if (solicitacao == null)
            {
                return NotFound();
            }

            var model = _mapper
                .Map<SolicitacaoEntregaViewModel>(solicitacao);

            return View(
                "~/Views/AcompanharEntrega/AcompanharDetalhes.cshtml",
                model);
        }

        // GET: SolicitacaoEntregaController/Cancelar/5
        // Cancelar com estorno: mostra a solicitação e quanto será estornado.
        public ActionResult Cancelar(uint id)
        {
            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            return View(MontarCancelarViewModel(solicitacaoEntrega));
        }

        // POST: SolicitacaoEntregaController/Cancelar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Cancelar(uint id, IFormCollection collection)
        {
            var solicitacaoEntrega = _solicitacaoEntregaService.Get(id);

            if (solicitacaoEntrega == null)
            {
                return NotFound();
            }

            try
            {
                var quantidadeEstornada = _solicitacaoEntregaService.CancelWithRefund(id);

                TempData["Sucesso"] = quantidadeEstornada > 0
                    ? $"Solicitação BIP-{id} cancelada. {quantidadeEstornada} pagamento(s) estornado(s)."
                    : $"Solicitação BIP-{id} cancelada. Não havia pagamentos para estornar.";
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);

                return View(MontarCancelarViewModel(solicitacaoEntrega));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Index));
        }

        // Monta os dados da tela de cancelamento com o resumo do estorno.
        private CancelarSolicitacaoViewModel MontarCancelarViewModel(
            Solicitacaoentrega solicitacaoEntrega)
        {
            var pagamentos = _solicitacaoEntregaService
                .GetRefundablePayments(solicitacaoEntrega.Id)
                .ToList();

            return new CancelarSolicitacaoViewModel
            {
                Solicitacao = _mapper.Map<SolicitacaoEntregaViewModel>(solicitacaoEntrega),
                QuantidadePagamentosEstorno = pagamentos.Count,
                ValorEstorno = pagamentos.Sum(p => p.Valor)
            };
        }
    }
}
