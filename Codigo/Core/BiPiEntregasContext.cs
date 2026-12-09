
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace Core;

public partial class BiPiEntregasContext : DbContext
{
    public BiPiEntregasContext()
    {
    }

    public BiPiEntregasContext(
        DbContextOptions<BiPiEntregasContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Banco> Bancos { get; set; }

    public virtual DbSet<Cartaocredito> Cartaocreditos { get; set; }

    public virtual DbSet<Dadosbancario> Dadosbancarios { get; set; }

    public virtual DbSet<Pagamento> Pagamentos { get; set; }

    public virtual DbSet<Pessoa> Pessoas { get; set; }

    public virtual DbSet<PessoaPerfil> PessoaPerfis { get; set; }

    public virtual DbSet<Solicitacaoentrega> Solicitacaoentregas { get; set; }

    public virtual DbSet<Repasse> Repasses { get; set; }

    protected override void OnConfiguring(
        DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            var connectionString = Environment.GetEnvironmentVariable(
                "BIPI_DB_CONNECTION");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "A variável de ambiente BIPI_DB_CONNECTION não foi configurada.");
            }

            optionsBuilder.UseMySQL(connectionString);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Banco>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("banco");

            entity.Property(e => e.Id).HasColumnName("id");

            entity.Property(e => e.Nome)
                .HasMaxLength(50)
                .HasColumnName("nome");
        });

        modelBuilder.Entity<Cartaocredito>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("cartaocredito");

            entity.HasIndex(
                e => e.IdPessoa,
                "fk_CartaoCredito_Pessoa1_idx");

            entity.Property(e => e.Id).HasColumnName("id");

            entity.Property(e => e.Cvv)
                .HasMaxLength(4)
                .IsFixedLength()
                .HasColumnName("cvv");

            entity.Property(e => e.IdPessoa)
                .HasColumnName("idPessoa");

            entity.Property(e => e.NomeCartao)
                .HasMaxLength(50)
                .HasColumnName("nomeCartao");

            entity.Property(e => e.NumeroCartao)
                .HasMaxLength(19)
                .IsFixedLength()
                .HasColumnName("numeroCartao");

            entity.Property(e => e.TipoCartao)
                .HasComment("CREDITO = C\nDEBITO = D")
                .HasColumnType("enum('C','D')")
                .HasColumnName("tipoCartao");

            entity.Property(e => e.Validade)
                .HasMaxLength(5)
                .IsFixedLength()
                .HasColumnName("validade");

            entity.HasOne(d => d.IdPessoaNavigation)
                .WithMany(p => p.Cartaocreditos)
                .HasForeignKey(d => d.IdPessoa)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_CartaoCredito_Pessoa1");
        });

        modelBuilder.Entity<Dadosbancario>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("dadosbancario");

            entity.HasIndex(
                e => e.IdBanco,
                "fk_DadosBancario_Banco1_idx");

            entity.HasIndex(
                e => e.IdPessoa,
                "fk_DadosBancarios_Pessoa1_idx");

            entity.Property(e => e.Id).HasColumnName("id");

            entity.Property(e => e.Agencia)
                .HasMaxLength(10)
                .IsFixedLength()
                .HasColumnName("agencia");

            entity.Property(e => e.Conta)
                .HasMaxLength(20)
                .HasComment("CONTA CORRENTE = C\nCONTA POPANÇA = P")
                .HasColumnName("conta");

            entity.Property(e => e.CpfTitular)
                .HasMaxLength(11)
                .IsFixedLength()
                .HasColumnName("cpfTitular");

            entity.Property(e => e.IdBanco)
                .HasColumnName("idBanco");

            entity.Property(e => e.IdPessoa)
                .HasColumnName("idPessoa");

            entity.Property(e => e.NomeTitular)
                .HasMaxLength(50)
                .HasColumnName("nomeTitular");

            entity.Property(e => e.TipoConta)
                .HasColumnType("enum('C','P')")
                .HasColumnName("tipoConta");

            entity.HasOne(d => d.IdBancoNavigation)
                .WithMany(p => p.Dadosbancarios)
                .HasForeignKey(d => d.IdBanco)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_DadosBancario_Banco1");

            entity.HasOne(d => d.IdPessoaNavigation)
                .WithMany(p => p.Dadosbancarios)
                .HasForeignKey(d => d.IdPessoa)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_DadosBancarios_Pessoa1");
        });

        modelBuilder.Entity<Pagamento>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("pagamento");

            entity.HasIndex(
                e => e.IdSolicitacaoEntrega,
                "ix_pagamento_solicitacao");

            entity.Property(e => e.Id).HasColumnName("id");

            entity.Property(e => e.DataEstorno)
                .HasColumnType("datetime")
                .HasColumnName("dataEstorno");

            entity.Property(e => e.DataPagamento)
                .HasColumnType("datetime")
                .HasColumnName("dataPagamento");

            entity.Property(e => e.IdSolicitacaoEntrega)
                .HasColumnName("idSolicitacaoEntrega");

            entity.Property(e => e.Status)
                .HasColumnType("enum('P','A','R','E')")
                .HasColumnName("status");

            entity.Property(e => e.Tipo)
                .HasColumnType("enum('P','C')")
                .HasColumnName("tipo");

            entity.Property(e => e.Valor)
                .HasPrecision(10)
                .HasColumnName("valor");

            entity.HasOne(d => d.IdSolicitacaoEntregaNavigation)
                .WithMany(p => p.Pagamentos)
                .HasForeignKey(d => d.IdSolicitacaoEntrega)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_pagamento_solicitacao");
        });

        modelBuilder.Entity<Pessoa>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("pessoa");

            entity.HasIndex(e => e.Cpf, "uq_pessoa_cpf")
                .IsUnique();

            entity.HasIndex(e => e.Email, "uq_pessoa_email")
                .IsUnique();

            entity.Property(e => e.Id)
                .HasColumnName("id");

            entity.Property(e => e.Cep)
                .HasMaxLength(8)
                .IsFixedLength()
                .HasColumnName("cep");

            entity.Property(e => e.Cidade)
                .HasMaxLength(30)
                .HasColumnName("cidade");

            entity.Property(e => e.Cnh)
                .HasMaxLength(15)
                .IsFixedLength()
                .HasColumnName("cnh");

            entity.Property(e => e.Complemento)
                .HasMaxLength(50)
                .HasColumnName("complemento");

            entity.Property(e => e.Cpf)
                .HasMaxLength(11)
                .IsFixedLength()
                .HasColumnName("cpf");

            entity.Property(e => e.DataNascimento)
                .HasColumnType("date")
                .HasColumnName("dataNascimento");

            entity.Property(e => e.DocumentoVeiculo)
                .HasColumnType("mediumblob")
                .HasColumnName("documentoVeiculo");

            entity.Property(e => e.Email)
                .HasMaxLength(75)
                .HasColumnName("email");

            entity.Property(e => e.FotoResidencia)
                .HasColumnType("blob")
                .HasColumnName("fotoResidencia");

            entity.Property(e => e.Nome)
                .HasMaxLength(100)
                .HasColumnName("nome");

            entity.Property(e => e.Numero)
                .HasMaxLength(10)
                .HasColumnName("numero");

            entity.Property(e => e.Papel)
                .HasComment(
                    "SOLICITANTE = S\nENTREGADOR = E\nADMINISTRADOR = A")
                .HasColumnType("enum('S','E','A')")
                .HasColumnName("papel");

            entity.Property(e => e.Placa)
                .HasMaxLength(7)
                .IsFixedLength()
                .HasColumnName("placa");

            entity.Property(e => e.Rua)
                .HasMaxLength(100)
                .HasColumnName("rua");

            entity.Property(e => e.Status)
                .HasColumnType("enum('A','I','P')")
                .HasColumnName("status");

            // Armazena somente o hash da senha.
            entity.Property(e => e.SenhaHash)
                .HasMaxLength(255)
                .HasColumnName("senhaHash")
                .IsRequired(false);

            entity.Property(e => e.MotivoRejeicao)
                .HasMaxLength(500)
                .HasColumnName("motivoRejeicao");

            entity.Property(e => e.Telefone)
                .HasMaxLength(11)
                .HasColumnName("telefone");

            entity.Property(e => e.Veiculo)
                .HasMaxLength(45)
                .HasColumnName("veiculo");
        });

        modelBuilder.Entity<PessoaPerfil>(entity =>
        {
            entity.HasKey(e => new
            {
                e.IdPessoa,
                e.Papel
            });

            entity.ToTable("pessoaperfil");

            entity.Property(e => e.IdPessoa)
                .HasColumnName("idPessoa");

            entity.Property(e => e.Papel)
                .HasColumnType("enum('S','E','A')")
                .HasColumnName("papel");

            entity.Property(e => e.Status)
                .HasColumnType("enum('A','I','P')")
                .HasColumnName("status");

            entity.HasOne(e => e.Pessoa)
                .WithMany(p => p.PessoaPerfis)
                .HasForeignKey(e => e.IdPessoa)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_pessoaperfil_pessoa");
        });

        modelBuilder.Entity<Solicitacaoentrega>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("solicitacaoentrega");

            entity.HasIndex(
                e => e.IdEntregador,
                "ix_solicitacao_entregador");

            entity.HasIndex(
                e => e.IdSolicitante,
                "ix_solicitacao_solicitante");

            entity.Property(e => e.Id)
                .HasColumnName("id");

            entity.Property(e => e.BairroDestino)
                .HasMaxLength(100)
                .HasColumnName("bairroDestino");

            entity.Property(e => e.BairroOrigem)
                .HasMaxLength(100)
                .HasColumnName("bairroOrigem");

            entity.Property(e => e.CepDestino)
                .HasMaxLength(8)
                .IsFixedLength()
                .HasColumnName("cepDestino");

            entity.Property(e => e.CepOrigem)
                .HasMaxLength(8)
                .IsFixedLength()
                .HasColumnName("cepOrigem");

            entity.Property(e => e.CidadeDestino)
                .HasMaxLength(100)
                .HasColumnName("cidadeDestino");

            entity.Property(e => e.CidadeOrigem)
                .HasMaxLength(100)
                .HasColumnName("cidadeOrigem");

            entity.Property(e => e.DataCriacao)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("dataCriacao");

            entity.Property(e => e.DescricaoItem)
                .HasMaxLength(255)
                .HasColumnName("descricaoItem");

            entity.Property(e => e.Dimensoes)
                .HasMaxLength(30)
                .HasColumnName("dimensoes");

            entity.Property(e => e.IdEntregador)
                .HasColumnName("idEntregador");

            entity.Property(e => e.IdSolicitante)
                .HasColumnName("idSolicitante");

            entity.Property(e => e.NumeroDestino)
                .HasMaxLength(100)
                .HasColumnName("numeroDestino");

            entity.Property(e => e.NumeroOrigem)
                .HasMaxLength(100)
                .HasColumnName("numeroOrigem");

            entity.Property(e => e.Peso)
                .HasPrecision(8)
                .HasColumnName("peso");

            entity.Property(e => e.RuaDestino)
                .HasMaxLength(100)
                .HasColumnName("ruaDestino");

            entity.Property(e => e.RuaOrigem)
                .HasMaxLength(100)
                .HasColumnName("ruaOrigem");

            entity.Property(e => e.Status)
                .HasColumnType(
                    "enum('PENDENTE','EM_ANDAMENTO','CONCLUIDA','CANCELADA')")
                .HasColumnName("status");

            entity.Property(e => e.ValorFrete)
                .HasPrecision(10)
                .HasColumnName("valorFrete");

            entity.HasOne(d => d.IdEntregadorNavigation)
                .WithMany(
                    p => p.SolicitacaoentregaIdEntregadorNavigations)
                .HasForeignKey(d => d.IdEntregador)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_solicitacao_entregador");

            entity.HasOne(d => d.IdSolicitanteNavigation)
                .WithMany(
                    p => p.SolicitacaoentregaIdSolicitanteNavigations)
                .HasForeignKey(d => d.IdSolicitante)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_solicitacao_solicitante");
        });

        modelBuilder.Entity<Repasse>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("repasse");

            entity.HasIndex(
                e => e.IdEntregador,
                "fk_Repasse_Pessoa1_idx");

            entity.HasIndex(
                e => e.IdDadosBancario,
                "fk_Repasse_DadosBancario1_idx");

            entity.Property(e => e.Id).HasColumnName("id");

            entity.Property(e => e.Valor)
                .HasPrecision(10, 2)
                .HasColumnName("valor");

            entity.Property(e => e.DataSolicitacao)
                .HasColumnType("datetime")
                .HasColumnName("dataSolicitacao");

            entity.Property(e => e.DataPagamento)
                .HasColumnType("datetime")
                .HasColumnName("dataPagamento");

            entity.Property(e => e.Status)
                .HasColumnType("enum('S','P','R')")
                .HasComment("SOLICITADO = S\nPAGO = P\nRECUSADO = R")
                .HasColumnName("status");

            entity.Property(e => e.IdEntregador)
                .HasColumnName("idEntregador");

            entity.Property(e => e.IdDadosBancario)
                .HasColumnName("idDadosBancario");

            entity.HasOne(d => d.IdEntregadorNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdEntregador)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_Repasse_Pessoa1");

            entity.HasOne(d => d.IdDadosBancarioNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdDadosBancario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_Repasse_DadosBancario1");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
