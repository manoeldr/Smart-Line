using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartLine.Core.Entities.Global;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Plc;

namespace SmartLine.Infrastructure.Data.Configurations;

// Tabelas de PLC (ADR 0012). As linhas somem com a tabela (Cascade). Nenhuma medição aponta
// para estas tabelas: o acompanhamento guarda a própria cópia, então excluir é sempre livre.

public class TabelaPlcCadastroConfiguration : IEntityTypeConfiguration<TabelaPlcCadastro>
{
    public void Configure(EntityTypeBuilder<TabelaPlcCadastro> b)
    {
        b.ToTable("TabelasPlc");
        b.Property(t => t.Nome).HasMaxLength(LimitesTabelaPlc.TamanhoMaximoNome).IsRequired();
        b.HasIndex(t => t.Nome).IsUnique();

        b.HasMany(t => t.Dados).WithOne(d => d.TabelaPlc)
            .HasForeignKey(d => d.TabelaPlcId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(t => t.Status).WithOne(s => s.TabelaPlc)
            .HasForeignKey(s => s.TabelaPlcId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TabelaPlcDadoConfiguration : IEntityTypeConfiguration<TabelaPlcDado>
{
    public void Configure(EntityTypeBuilder<TabelaPlcDado> b)
    {
        b.ToTable("TabelasPlcDados");
        b.HasIndex(d => new { d.TabelaPlcId, d.Dado }).IsUnique();
    }
}

public class TabelaPlcStatusConfiguration : IEntityTypeConfiguration<TabelaPlcStatus>
{
    public void Configure(EntityTypeBuilder<TabelaPlcStatus> b)
    {
        b.ToTable("TabelasPlcStatus");
        b.Property(s => s.Texto).HasMaxLength(TabelaPlc.TamanhoMaximoTexto).IsRequired();
        b.HasIndex(s => new { s.TabelaPlcId, s.Valor }).IsUnique();
    }
}
