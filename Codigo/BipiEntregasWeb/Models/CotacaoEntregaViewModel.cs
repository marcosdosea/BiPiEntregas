using System.ComponentModel.DataAnnotations;
using Core.Service;

namespace BipiEntregasWeb.Models
{
    public record CotacaoEntregaViewModel
    {
        [Required, StringLength(100)]
        public string RuaOrigem { get; init; } = "";
        [Required, StringLength(100)]
        public string NumeroOrigem { get; init; } = "";
        [Required, StringLength(100)]
        public string BairroOrigem { get; init; } = "";
        [Required, StringLength(100)]
        public string CidadeOrigem { get; init; } = "";
        [Required, RegularExpression(@"[0-9]{8}")]
        public string CepOrigem { get; init; } = "";

        [Required, StringLength(100)]
        public string RuaDestino { get; init; } = "";
        [Required, StringLength(100)]
        public string NumeroDestino { get; init; } = "";
        [Required, StringLength(100)]
        public string BairroDestino { get; init; } = "";
        [Required, StringLength(100)]
        public string CidadeDestino { get; init; } = "";
        [Required, RegularExpression(@"[0-9]{8}")]
        public string CepDestino { get; init; } = "";

        [Required, RegularExpression("Pequeno|Medio|Grande|ExtraGrande")]
        public string TamanhoAproximado { get; init; } = "";
    }

    public sealed record ConfirmacaoEntregaViewModel : CotacaoEntregaViewModel
    {
        [Required, StringLength(255)]
        public string DescricaoItem { get; init; } = "";
        [Required, RegularExpression("ate1|1a5|5a15|15a30|acima30")]
        public string FaixaPeso { get; init; } = "";
        [Required, RegularExpression("P|C")]
        public string MetodoPagamento { get; init; } = "";
        public Guid CodigoCotacao { get; init; }

        public CotacaoEntregaViewModel DadosCotados() => new()
        {
            RuaOrigem = RuaOrigem,
            NumeroOrigem = NumeroOrigem,
            BairroOrigem = BairroOrigem,
            CidadeOrigem = CidadeOrigem,
            CepOrigem = CepOrigem,
            RuaDestino = RuaDestino,
            NumeroDestino = NumeroDestino,
            BairroDestino = BairroDestino,
            CidadeDestino = CidadeDestino,
            CepDestino = CepDestino,
            TamanhoAproximado = TamanhoAproximado
        };
    }

    internal sealed record CotacaoValidada(
        uint IdSolicitante, CotacaoEntregaViewModel Dados, ResultadoRota Rota, decimal Valor)
    {
        public uint? IdSolicitacao { get; set; }
    }
}
