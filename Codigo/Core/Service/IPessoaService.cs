
namespace Core.Service
{
    public interface IPessoaService
    {
        uint Create(Pessoa pessoa);
        string GerarHashSenha(Pessoa pessoa, string senha);
        bool ExisteCadastro(string cpf, string email);

        void SolicitarPerfilEntregador(
            uint idPessoa,
            string cnh,
            string veiculo,
            string placa,
            byte[] documentoVeiculo);

        void Edit(Pessoa pessoa);
        void Delete(uint id);

        Pessoa? Get(uint id);
        IEnumerable<Pessoa> GetAll();
        IEnumerable<Pessoa> GetAll(string status);

        IEnumerable<Pessoa> GetPendingDeliveryRegistrations();

        IReadOnlyList<PessoaAdministrativa> ListarAdministrativo(string? busca, string? papel, string? status);
        DocumentosPessoa? ConsultarDocumentos(uint id);
        byte[]? ObterArquivo(uint id, string tipo);
        bool SessaoValida(uint id, IReadOnlyCollection<string> papeis);
        AlteracaoStatusPessoa AlterarStatus(uint id, bool ativo);

        void Activate(uint id);
        void ApproveRegistration(uint id);
        void RejectRegistration(uint id, string motivo);

        // Autenticação por e-mail e senha
        Pessoa? Autenticar(string email, string senha);
    }
}
