
using System;
using System.Collections.Generic;
using System.Linq;
using Core;
using Core.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
namespace Service
{
    public class PessoaService : IPessoaService
    {
        private readonly BiPiEntregasContext _context;

        public PessoaService(BiPiEntregasContext context)
        {
            _context = context;
        }

        public string GerarHashSenha(Pessoa pessoa, string senha)
        {
            return new PasswordHasher<Pessoa>().HashPassword(pessoa, senha);
        }

        public bool ExisteCadastro(string cpf, string email)
        {
            var emailNormalizado = email.Trim().ToLowerInvariant();
            return _context.Pessoas.Any(pessoa =>
                pessoa.Cpf == cpf || pessoa.Email.ToLower() == emailNormalizado);
        }

        // Criar uma nova pessoa e registrar seus perfis.
        public uint Create(Pessoa pessoa)
        {
            // Registra o perfil informado no cadastro.
            if (!pessoa.PessoaPerfis.Any(p => p.Papel == pessoa.Papel))
            {
                pessoa.PessoaPerfis.Add(new PessoaPerfil
                {
                    Papel = pessoa.Papel,
                    Status = pessoa.Status
                });
            }

            // Todo entregador também possui o perfil de solicitante.
            if (pessoa.Papel == "E" &&
                !pessoa.PessoaPerfis.Any(p => p.Papel == "S"))
            {
                pessoa.PessoaPerfis.Add(new PessoaPerfil
                {
                    Papel = "S",
                    Status = "A"
                });
            }

            _context.Pessoas.Add(pessoa);
            _context.SaveChanges();

            return pessoa.Id;
        }

        // Permite que um solicitante também se cadastre como entregador.
        public void SolicitarPerfilEntregador(
            uint idPessoa,
            string cnh,
            string veiculo,
            string placa,
            byte[] documentoVeiculo)
        {
            // Localiza a pessoa e seus perfis cadastrados.
            var pessoa = _context.Pessoas
                .Include(p => p.PessoaPerfis)
                .FirstOrDefault(p => p.Id == idPessoa);

            if (pessoa == null)
            {
                throw new KeyNotFoundException(
                    "Pessoa não encontrada.");
            }

            // Somente solicitantes ativos podem solicitar o perfil.
            if (pessoa.Status != "A" || !pessoa.PessoaPerfis.Any(p =>
                p.Papel == "S" && p.Status == "A"))
            {
                throw new InvalidOperationException(
                    "É necessário ser um solicitante ativo.");
            }

            // Impede a duplicação do perfil de entregador.
            if (pessoa.PessoaPerfis.Any(p => p.Papel == "E"))
            {
                throw new InvalidOperationException(
                    "Esta pessoa já possui um cadastro de entregador.");
            }

            // Valida os dados obrigatórios.
            if (string.IsNullOrWhiteSpace(cnh) ||
                string.IsNullOrWhiteSpace(veiculo) ||
                string.IsNullOrWhiteSpace(placa) ||
                documentoVeiculo == null ||
                documentoVeiculo.Length == 0)
            {
                throw new ArgumentException(
                    "Informe os dados e o documento do veículo.");
            }

            // Reaproveita o cadastro existente.
            pessoa.Cnh = cnh.Trim();
            pessoa.Veiculo = veiculo.Trim();
            pessoa.Placa = placa.Trim();
            pessoa.DocumentoVeiculo = documentoVeiculo;

            // Adiciona somente o perfil de entregador.
            pessoa.PessoaPerfis.Add(new PessoaPerfil
            {
                Papel = "E",
                Status = "P"
            });

            _context.SaveChanges();
        }

        public void Delete(uint id)
        {
            if (AlterarStatus(id, false) == AlteracaoStatusPessoa.UltimoAdministrador)
                throw new InvalidOperationException("O último administrador ativo não pode ser desativado.");
        }

        public void Edit(Pessoa pessoa)
        {
            if (_context.Entry(pessoa).State == EntityState.Detached)
                _context.Pessoas.Update(pessoa);

            _context.SaveChanges();
        }

        public void Activate(uint id)
        {
            AlterarStatus(id, true);
        }

        public AlteracaoStatusPessoa AlterarStatus(uint id, bool ativo)
        {
            // As leituras e a alteração ocorrem na mesma transação para proteger
            // o último administrador inclusive em requisições concorrentes.
            using var transacao = _context.Database.IsRelational()
                ? _context.Database.BeginTransaction(System.Data.IsolationLevel.Serializable)
                : null;
            var pessoa = _context.Pessoas.SingleOrDefault(p => p.Id == id);
            if (pessoa is null)
                return AlteracaoStatusPessoa.PessoaNaoEncontrada;

            if (!ativo && pessoa.Status == "A" &&
                _context.Pessoas.Any(p => p.Id == id && p.PessoaPerfis.Any(perfil =>
                    perfil.Papel == "A" && perfil.Status == "A")) &&
                !_context.Pessoas.Any(p => p.Id != id && p.Status == "A" &&
                    p.PessoaPerfis.Any(perfil => perfil.Papel == "A" && perfil.Status == "A")))
            {
                return AlteracaoStatusPessoa.UltimoAdministrador;
            }

            pessoa.Status = ativo ? "A" : "I";
            _context.SaveChanges();
            transacao?.Commit();
            return AlteracaoStatusPessoa.Concluida;
        }

        public IReadOnlyList<PessoaAdministrativa> ListarAdministrativo(
            string? busca, string? papel, string? status)
        {
            var consulta = _context.Pessoas.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(busca))
            {
                var termo = busca.Trim();
                consulta = consulta.Where(p => p.Nome.Contains(termo) ||
                    p.Cpf.Contains(termo) || p.Email.Contains(termo));
            }

            if (papel is "A" or "E" or "S")
                consulta = consulta.Where(p => p.PessoaPerfis.Any(perfil => perfil.Papel == papel));

            if (status is "A" or "I" or "P")
                consulta = consulta.Where(p => p.Status == status);

            return consulta.OrderBy(p => p.Nome).ThenBy(p => p.Id)
                .Select(p => new PessoaAdministrativa(p.Id, p.Nome, p.Cpf, p.Email, p.Status,
                    p.PessoaPerfis.OrderBy(perfil => perfil.Papel)
                        .Select(perfil => new PerfilAdministrativo(perfil.Papel, perfil.Status)).ToList()))
                .ToList();
        }

        public DocumentosPessoa? ConsultarDocumentos(uint id)
        {
            return _context.Pessoas.Where(p => p.Id == id)
                .Select(p => new DocumentosPessoa(p.Nome, p.Cnh, p.Veiculo, p.Placa,
                    p.DocumentoVeiculo != null && p.DocumentoVeiculo.Length > 0,
                    p.FotoResidencia != null && p.FotoResidencia.Length > 0))
                .SingleOrDefault();
        }

        public byte[]? ObterArquivo(uint id, string tipo)
        {
            var pessoa = _context.Pessoas.Where(p => p.Id == id);
            return tipo switch
            {
                "veiculo" => pessoa.Select(p => p.DocumentoVeiculo).SingleOrDefault(),
                "residencia" => pessoa.Select(p => p.FotoResidencia).SingleOrDefault(),
                _ => null
            };
        }

        public bool SessaoValida(uint id, IReadOnlyCollection<string> papeis)
        {
            var perfis = _context.Pessoas.Where(p => p.Id == id && p.Status == "A")
                .SelectMany(p => p.PessoaPerfis)
                .Where(perfil => perfil.Status == "A")
                .Select(perfil => perfil.Papel)
                .ToList();

            if (perfis.Contains("A"))
                return papeis.Count == 1 && papeis.Contains("A");

            return papeis.Count > 0 && papeis.All(perfis.Contains);
        }

        // Buscar uma pessoa pelo ID.
        public Pessoa? Get(uint id)
        {
            return _context.Pessoas.Find(id);
        }

        // Listar todas as pessoas.
        public IEnumerable<Pessoa> GetAll()
        {
            return _context.Pessoas
                .AsNoTracking()
                .ToList();
        }

        // Listar pessoas pelo status geral.
        // Mantido para compatibilidade com o código existente.
        public IEnumerable<Pessoa> GetAll(string status)
        {
            return _context.Pessoas
                .Include(p => p.PessoaPerfis)
                .AsNoTracking()
                .Where(p => p.Status == status)
                .ToList();
        }

        // Consultar entregadores pendentes de aprovação.
        public IEnumerable<Pessoa> GetPendingDeliveryRegistrations()
        {
            return _context.Pessoas
                .AsNoTracking()
                .Where(pessoa => pessoa.PessoaPerfis.Any(perfil =>
                    perfil.Papel == "E" && perfil.Status == "P"))
                .ToList();
        }

        // Aprovar somente o perfil de entregador.
        public void ApproveRegistration(uint id)
        {
            var pessoa = GetPendingDeliveryPerson(id);

            var perfilEntregador = pessoa.PessoaPerfis
                .First(p => p.Papel == "E" && p.Status == "P");

            perfilEntregador.Status = "A";

            // Limpa o motivo de rejeição anterior.
            pessoa.MotivoRejeicao = null;

            _context.SaveChanges();
        }

        // Rejeitar somente o perfil de entregador.
        public void RejectRegistration(uint id, string motivo)
        {
            if (string.IsNullOrWhiteSpace(motivo))
            {
                throw new ArgumentException(
                    "Informe o motivo da rejeição.",
                    nameof(motivo));
            }

            var motivoTratado = motivo.Trim();

            if (motivoTratado.Length > 500)
            {
                throw new ArgumentException(
                    "O motivo deve ter no máximo 500 caracteres.",
                    nameof(motivo));
            }

            var pessoa = GetPendingDeliveryPerson(id);

            var perfilEntregador = pessoa.PessoaPerfis
                .First(p => p.Papel == "E" && p.Status == "P");

            perfilEntregador.Status = "I";

            // Registra o motivo da rejeição.
            pessoa.MotivoRejeicao = motivoTratado;

            _context.SaveChanges();
        }

        // Localizar uma pessoa com perfil de entregador pendente.
        private Pessoa GetPendingDeliveryPerson(uint id)
        {
            var pessoa = _context.Pessoas
                .Include(p => p.PessoaPerfis)
                .FirstOrDefault(p => p.Id == id);

            if (pessoa is null)
            {
                throw new KeyNotFoundException(
                    "Cadastro não encontrado.");
            }

            // Verifica especificamente o perfil de entregador.
            var entregadorPendente = pessoa.PessoaPerfis.Any(p =>
                p.Papel == "E" && p.Status == "P");

            if (!entregadorPendente)
            {
                throw new InvalidOperationException(
                    "Esta pessoa não possui um cadastro de entregador pendente.");
            }

            return pessoa;
        }


        public Pessoa? Autenticar(string email, string senha)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(senha))
            {
                return null;
            }

            var pessoa = _context.Pessoas
                .AsNoTracking()
                .Include(p => p.PessoaPerfis)
                .FirstOrDefault(p =>
                    p.Email == email.Trim() &&
                    p.Status == "A");


            if (pessoa == null ||
                string.IsNullOrWhiteSpace(pessoa.SenhaHash))
            {
                return null;
            }

            var hasher = new PasswordHasher<Pessoa>();

            var resultado = hasher.VerifyHashedPassword(
                pessoa,
                pessoa.SenhaHash,
                senha);

            if (resultado == PasswordVerificationResult.Failed)
            {
                return null;
            }

            return pessoa;
        }

    }
}
