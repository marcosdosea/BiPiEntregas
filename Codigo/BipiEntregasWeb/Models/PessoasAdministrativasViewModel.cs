using Core.Service;

namespace BipiEntregasWeb.Models;

public sealed record PessoasAdministrativasViewModel(
    string? Busca, string? Papel, string? Status, IReadOnlyList<PessoaAdministrativa> Pessoas);

public sealed record DocumentosAdministrativosViewModel(uint Id, DocumentosPessoa Documentos);

public sealed record AlterarStatusPessoaViewModel(uint Id, string Nome, bool Ativo);
