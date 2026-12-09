using System;
using System.Collections.Generic;

namespace Core.Service
{
    public interface IGanhosService
    {
        // Consultar ganhos por período
        ResumoGanhos ConsultarGanhos(
            uint idEntregador,
            DateTime? dataInicio = null,
            DateTime? dataFim = null);

        // Dados bancários do entregador
        uint CadastrarContaBancaria(Dadosbancario dadosBancario);
        IEnumerable<Dadosbancario> GetContasBancarias(uint idEntregador);
        IEnumerable<Banco> GetBancos();
    }
}
