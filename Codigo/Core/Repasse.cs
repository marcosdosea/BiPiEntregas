using System;
using System.Collections.Generic;

namespace Core;

public partial class Repasse
{
    public uint Id { get; set; }

    public decimal Valor { get; set; }

    public DateTime DataSolicitacao { get; set; }

    public DateTime? DataPagamento { get; set; }

    /// <summary>
    /// SOLICITADO = S
    /// PAGO = P
    /// RECUSADO = R
    /// </summary>
    public string Status { get; set; } = null!;

    public uint IdEntregador { get; set; }

    public uint IdDadosBancario { get; set; }

    public virtual Pessoa IdEntregadorNavigation { get; set; } = null!;

    public virtual Dadosbancario IdDadosBancarioNavigation { get; set; } = null!;
}
