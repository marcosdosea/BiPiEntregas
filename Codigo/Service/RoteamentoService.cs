
using Core.Service;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Service
{
    public class RoteamentoService : IRoteamentoService
    {
        private readonly IHttpClientFactory _httpClientFactory;

        private record Coordenadas(double Latitude, double Longitude);

        private static readonly ConcurrentDictionary<string, Coordenadas>
            CacheEnderecos = new(StringComparer.OrdinalIgnoreCase);

        private static readonly SemaphoreSlim LimiteConsultas = new(1, 1);

        private static DateTimeOffset ultimaConsulta =
            DateTimeOffset.MinValue;

        public RoteamentoService(
            IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public async Task<ResultadoRota> CalcularRotaAsync(
            string enderecoOrigem,
            string enderecoDestino,
            CancellationToken cancellationToken = default)
        {
            var origem = await LocalizarAsync(
                enderecoOrigem, cancellationToken);

            var destino = await LocalizarAsync(
                enderecoDestino, cancellationToken);

            var cliente = _httpClientFactory.CreateClient("OSRM");

            string coordenadaOrigem = FormatarCoordenada(origem);
            string coordenadaDestino = FormatarCoordenada(destino);

            string url =
                "https://router.project-osrm.org/route/v1/driving/" +
                coordenadaOrigem + ";" +
                coordenadaDestino +
                "?overview=false";

            using var resposta = await cliente.GetAsync(
                url, cancellationToken);

            resposta.EnsureSuccessStatusCode();

            using var json = JsonDocument.Parse(
                await resposta.Content.ReadAsStringAsync(
                    cancellationToken));

            var raiz = json.RootElement;

            if (!raiz.TryGetProperty("code", out var codigo) ||
                codigo.GetString() != "Ok" ||
                !raiz.TryGetProperty("routes", out var rotas) ||
                rotas.GetArrayLength() == 0)
            {
                throw new InvalidOperationException(
                    "Não foi encontrada uma rota entre os endereços.");
            }

            var rota = rotas[0];

            decimal distanciaKm =
                (decimal)rota.GetProperty("distance").GetDouble() / 1000m;

            int tempoMinutos = (int)Math.Ceiling(
                rota.GetProperty("duration").GetDouble() / 60.0);

            return new ResultadoRota(
                distanciaKm,
                tempoMinutos);
        }

        private async Task<Coordenadas> LocalizarAsync(
            string endereco,
            CancellationToken cancellationToken)
        {
            string chave = endereco.Trim();

            if (CacheEnderecos.TryGetValue(chave, out var encontrado))
                return encontrado;

            // Limita as consultas ao Nominatim neste processo.
            await LimiteConsultas.WaitAsync(cancellationToken);

            try
            {
                if (CacheEnderecos.TryGetValue(chave, out encontrado))
                    return encontrado;

                var espera =
                    ultimaConsulta.AddSeconds(1) -
                    DateTimeOffset.UtcNow;

                if (espera > TimeSpan.Zero)
                {
                    await Task.Delay(espera, cancellationToken);
                }

                ultimaConsulta = DateTimeOffset.UtcNow;

                var cliente =
                    _httpClientFactory.CreateClient("Nominatim");

                string url =
                    "https://nominatim.openstreetmap.org/search" +
                    "?format=jsonv2&limit=1&countrycodes=br&q=" +
                    Uri.EscapeDataString(chave);

                using var resposta = await cliente.GetAsync(
                    url, cancellationToken);

                resposta.EnsureSuccessStatusCode();

                using var json = JsonDocument.Parse(
                    await resposta.Content.ReadAsStringAsync(
                        cancellationToken));

                var resultados = json.RootElement;

                if (resultados.GetArrayLength() == 0)
                {
                    throw new InvalidOperationException(
                        "Endereço não encontrado no mapa: " + chave);
                }

                var local = resultados[0];

                double latitude = double.Parse(
                    local.GetProperty("lat").GetString()!,
                    CultureInfo.InvariantCulture);

                double longitude = double.Parse(
                    local.GetProperty("lon").GetString()!,
                    CultureInfo.InvariantCulture);

                var coordenadas = new Coordenadas(
                    latitude,
                    longitude);

                CacheEnderecos.TryAdd(chave, coordenadas);

                return coordenadas;
            }
            finally
            {
                LimiteConsultas.Release();
            }
        }

        private static string FormatarCoordenada(Coordenadas ponto)
        {
            return ponto.Longitude.ToString(
                CultureInfo.InvariantCulture) + "," +
                ponto.Latitude.ToString(
                    CultureInfo.InvariantCulture);
        }
    }
}
