using System;
using System.Collections.Generic;

namespace Core.Service
{
    public interface IRepasseService
    {
        // Consultar ganhos por período
        ResumoGanhos ConsultarGanhos(
            uint idEntregador,
            DateTime? dataInicio = null,
            DateTime? dataFim = null);

        decimal GetSaldoDisponivel(uint idEntregador);

        // Pedir repasse
        uint SolicitarRepasse(uint idEntregador, uint idDadosBancario, decimal valor);
        IEnumerable<Repasse> GetRepasses(uint idEntregador);

        // Dados bancários do entregador
        uint CadastrarContaBancaria(Dadosbancario dadosBancario);
        IEnumerable<Dadosbancario> GetContasBancarias(uint idEntregador);
        IEnumerable<Banco> GetBancos();
    }
}
