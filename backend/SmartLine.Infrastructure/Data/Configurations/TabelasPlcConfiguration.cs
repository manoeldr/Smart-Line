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

        b.HasMany(t => t.Linhas).WithOne(l => l.TabelaPlc)
            .HasForeignKey(l => l.TabelaPlcId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TabelaPlcLinhaConfiguration : IEntityTypeConfiguration<TabelaPlcLinha>
{
    public void Configure(EntityTypeBuilder<TabelaPlcLinha> b)
    {
        b.ToTable("TabelasPlcLinhas");
        b.Property(l => l.Texto).HasMaxLength(TabelaPlc.TamanhoMaximoTexto).IsRequired();

        // Sem índice único no texto: a regra "texto não repete" é do modelo puro, que não
        // diferencia maiúsculas; o banco diferenciaria.
        b.HasIndex(l => new { l.TabelaPlcId, l.Ordem });
    }
}
