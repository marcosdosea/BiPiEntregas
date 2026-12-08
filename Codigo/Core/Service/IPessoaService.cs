
namespace Core.Service
{
    public interface IPessoaService
    {
        uint Create(Pessoa pessoa);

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

        void Activate(uint id);
        void ApproveRegistration(uint id);
        void RejectRegistration(uint id, string motivo);

        // Autenticação por e-mail e senha
        Pessoa? Autenticar(string email, string senha);
    }
}
