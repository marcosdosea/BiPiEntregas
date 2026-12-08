namespace Core.Service;

public sealed record PessoaAdministrativa(
    uint Id, string Nome, string Cpf, string Email, string Status,
    IReadOnlyList<PerfilAdministrativo> Perfis);

public sealed record PerfilAdministrativo(string Papel, string Status);

public sealed record DocumentosPessoa(
    string Nome, string? Cnh, string? Veiculo, string? Placa,
    bool PossuiDocumentoVeiculo, bool PossuiFotoResidencia);

public enum AlteracaoStatusPessoa
{
    Concluida,
    PessoaNaoEncontrada,
    UltimoAdministrador
}
