namespace BipiEntregasWeb.Models;

internal sealed class CadastroPendenteViewModel
{
    public string Nome { get; init; } = string.Empty;
    public string Cpf { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Telefone { get; init; } = string.Empty;
    public DateTime DataNascimento { get; init; }
    public string Papel { get; init; } = string.Empty;
    public string SenhaHash { get; init; } = string.Empty;
}
