
using System;
using System.Collections.Generic;

namespace Core;

public partial class Pessoa
{
    public uint Id { get; set; }

    public string Cpf { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Nome { get; set; } = null!;

    public string Telefone { get; set; } = null!;

    public DateTime DataNascimento { get; set; }

   
    public string? Cep { get; set; }

    public string? Cidade { get; set; }

    public string? Rua { get; set; }

    public string? Numero { get; set; }

    public string? Complemento { get; set; }

    public byte[]? FotoResidencia { get; set; }

    
    public string? Veiculo { get; set; }

    public string? Placa { get; set; }

    public string? Cnh { get; set; }

    public byte[]? DocumentoVeiculo { get; set; }

    public string? MotivoRejeicao { get; set; }

    public string Status { get; set; } = null!;
    public string? SenhaHash { get; set; }


    /// <summary>
    /// SOLICITANTE = S
    /// ENTREGADOR = E
    /// ADMINISTRADOR = A
    /// </summary>
    public string Papel { get; set; } = null!;
    public virtual ICollection<PessoaPerfil> PessoaPerfis { get; set; } = new List<PessoaPerfil>();
    public virtual ICollection<Cartaocredito> Cartaocreditos { get; set; } = new List<Cartaocredito>();

    public virtual ICollection<Dadosbancario> Dadosbancarios { get; set; } = new List<Dadosbancario>();

    public virtual ICollection<Solicitacaoentrega> SolicitacaoentregaIdEntregadorNavigations { get; set; } = new List<Solicitacaoentrega>();

    public virtual ICollection<Solicitacaoentrega> SolicitacaoentregaIdSolicitanteNavigations { get; set; } = new List<Solicitacaoentrega>();
}
        