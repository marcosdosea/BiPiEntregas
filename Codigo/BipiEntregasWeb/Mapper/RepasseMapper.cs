using AutoMapper;
using Core;
using BipiEntregasWeb.Models;

namespace BipiEntregasWeb.Mapper
{
    public class RepasseMapper : Profile
    {
        public RepasseMapper()
        {
            CreateMap<Repasse, RepasseViewModel>()
                .ForMember(
                    destino => destino.Conta,
                    opcao => opcao.MapFrom(origem =>
                        origem.IdDadosBancarioNavigation == null
                            ? string.Empty
                            : (origem.IdDadosBancarioNavigation.IdBancoNavigation == null
                                ? string.Empty
                                : origem.IdDadosBancarioNavigation.IdBancoNavigation.Nome + " - ") +
                              "Ag. " + origem.IdDadosBancarioNavigation.Agencia.Trim() +
                              " / Conta " + origem.IdDadosBancarioNavigation.Conta));

            CreateMap<Dadosbancario, DadosBancarioViewModel>()
                .ForMember(
                    destino => destino.NomeBanco,
                    opcao => opcao.MapFrom(origem =>
                        origem.IdBancoNavigation == null
                            ? string.Empty
                            : origem.IdBancoNavigation.Nome))
                .ForMember(destino => destino.Bancos, opcao => opcao.Ignore());

            CreateMap<DadosBancarioViewModel, Dadosbancario>()
                .ForMember(destino => destino.IdPessoa, opcao => opcao.Ignore())
                .ForMember(destino => destino.IdBancoNavigation, opcao => opcao.Ignore())
                .ForMember(destino => destino.IdPessoaNavigation, opcao => opcao.Ignore());
        }
    }
}
