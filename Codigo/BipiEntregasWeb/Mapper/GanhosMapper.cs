using AutoMapper;
using Core;
using BipiEntregasWeb.Models;

namespace BipiEntregasWeb.Mapper
{
    public class GanhosMapper : Profile
    {
        public GanhosMapper()
        {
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
