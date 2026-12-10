using System.Threading;
using System.Threading.Tasks;

namespace Core.Service
{
    public record ResultadoRota(
        decimal DistanciaKm,
        int TempoMinutos);

    public interface IRoteamentoService
    {
        Task<ResultadoRota> CalcularRotaAsync(
            string enderecoOrigem,
            string enderecoDestino,
            CancellationToken cancellationToken = default);
    }
}
