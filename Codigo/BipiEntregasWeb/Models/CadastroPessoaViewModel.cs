
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BipiEntregasWeb.Models
{
    public class CadastroPessoaViewModel : IValidatableObject
    {
        [Required(ErrorMessage = "Informe o CPF.")]
        [RegularExpression("^[0-9]{11}$", ErrorMessage = "Informe os 11 dígitos do CPF.")]
        public string Cpf { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe seu nome.")]
        [StringLength(100)]
        public string Nome { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe seu e-mail.")]
        [EmailAddress(ErrorMessage = "E-mail inválido.")]
        [StringLength(75)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe seu telefone.")]
        [StringLength(11, MinimumLength = 10)]
        public string Telefone { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a data de nascimento.")]
        [DataType(DataType.Date)]
        public DateTime? DataNascimento { get; set; }

        [Required(ErrorMessage = "Informe uma senha.")]
        [MinLength(8, ErrorMessage = "Use pelo menos 8 caracteres.")]
        [DataType(DataType.Password)]
        public string Senha { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirme sua senha.")]
        [Compare(nameof(Senha),
            ErrorMessage = "As senhas não coincidem.")]
        [DataType(DataType.Password)]
        public string ConfirmarSenha { get; set; } = string.Empty;

        public bool AceitouTermos { get; set; }

        [Required(ErrorMessage = "Selecione um perfil.")]
        [RegularExpression("^(S|E)$",
            ErrorMessage = "Selecione Solicitante ou Entregador.")]
        public string Papel { get; set; } = string.Empty;

        // Validação obrigatória do aceite dos termos.
        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (!AceitouTermos)
            {
                yield return new ValidationResult(
                    "Aceite os termos para continuar.",
                    new[] { nameof(AceitouTermos) });
            }
        }
    }
}
