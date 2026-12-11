
using BipiEntregasWeb.Models;
using Core.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace BipiEntregasWeb.Controllers
{
    [Authorize(Roles = "Solicitante")]
    public class CotacaoEntregaController : Controller
    {
        private readonly IRoteamentoService _roteamento;
        private readonly ISolicitacaoEntregaService _entregas;
        private readonly ILogger<CotacaoEntregaController> _logger;

        public CotacaoEntregaController(
            IRoteamentoService roteamento,
            ISolicitacaoEntregaService entregas,
            ILogger<CotacaoEntregaController> logger)
        {
            _roteamento = roteamento;
            _entregas = entregas;
            _logger = logger;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Calcular(
            CotacaoEntregaViewModel dados,
            [FromServices] IMemoryCache cotacoes,
            CancellationToken cancellationToken)
        {
            if (HttpContext.Session.GetString("PerfilAtivo") != "S" ||
                !uint.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idSolicitante) ||
                HttpContext.Session.GetInt32("IdPessoa") is not int idSessao ||
                idSessao <= 0 || (uint)idSessao != idSolicitante)
            {
                return StatusCode(403, new { mensagem = "Entre novamente como solicitante." });
            }

            if (!ModelState.IsValid)
                return BadRequest(new { mensagem = "Confira os endereços, os CEPs e o tamanho da embalagem." });

            string origem = string.Join(", ", dados.NumeroOrigem + " " + dados.RuaOrigem,
                dados.CidadeOrigem, dados.CepOrigem, "Brasil");

            string destino = string.Join(", ", dados.NumeroDestino + " " + dados.RuaDestino,
                dados.CidadeDestino, dados.CepDestino, "Brasil");

            try
            {
                var rota = await _roteamento.CalcularRotaAsync(
                    origem, destino, cancellationToken);

                // O horário de pico ainda não foi configurado.
                // Por enquanto, não aplica o adicional de 30%.
                var preco = _entregas.CalcularEntrega(
                    rota.DistanciaKm,
                    dados.TamanhoAproximado,
                    pico: false);

                var codigo = Guid.NewGuid();
                cotacoes.Set(codigo, new CotacaoValidada(idSolicitante, dados, rota, preco.Total),
                    TimeSpan.FromMinutes(10));

                return Json(new
                {
                    codigo,
                    valor = preco.Total,
                    distanciaKm = Math.Round(rota.DistanciaKm, 1),
                    tempoMinutos = rota.TempoMinutos
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning("Erro de validação ao calcular rota: {Mensagem}", ex.Message);
                return BadRequest(new { mensagem = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Operação inválida ao calcular rota: {Mensagem}", ex.Message);
                return UnprocessableEntity(new
                {
                    mensagem = ex.Message
                });
            }

            catch (HttpRequestException ex)
            {
                _logger.LogError(
                    ex,
                    "Falha HTTP durante a cotação da entrega. Status: {StatusCode}",
                    ex.StatusCode);

                return StatusCode(503, new
                {
                    mensagem = "Serviço de mapas indisponível. Tente novamente."
                });
            }


            catch (TaskCanceledException ex)
                when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Timeout ao calcular rota");
                return StatusCode(503, new
                {
                    mensagem = "A consulta da rota demorou demais. Tente novamente."
                });
            }
            catch (OperationCanceledException ex)
                when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogInformation(ex, "Requisição cancelada pelo cliente");
                return StatusCode(499, new
                {
                    mensagem = "Requisição cancelada."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro inesperado ao calcular cotação de entrega");
                return StatusCode(503, new
                {
                    mensagem = "Serviço temporariamente indisponível. Por favor, tente novamente."
                });
            }
        }
    }
}
