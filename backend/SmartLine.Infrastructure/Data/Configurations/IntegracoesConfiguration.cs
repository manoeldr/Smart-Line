using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartLine.Core.Entities.Tenant;
using SmartLine.Core.Interfaces;

namespace SmartLine.Infrastructure.Data.Configurations;

// Mapeamento das entidades das integrações com aplicações externas (sistema de visão).
//
// Regras de exclusão:
// - As leituras somem com o equipamento (Cascade): sem o cadastro não há a que máquina ligá-las.
// - Tirar a máquina da linha não apaga o equipamento nem as leituras (SetNull): ele volta a
//   ficar "sem máquina" e pode ser ligado a outra.

public class ChaveApiConfiguration : IEntityTypeConfiguration<ChaveApi>
{
    public void Configure(EntityTypeBuilder<ChaveApi> b)
    {
        b.Property(c => c.Nome).HasMaxLength(LimitesChaveApi.TamanhoMaximoNome).IsRequired();
        b.Property(c => c.Final).HasMaxLength(8).IsRequired();

        // É pelo hash que a chamada encontra a chave (SHA-256 em hexadecimal = 64 caracteres).
        b.Property(c => c.Hash).HasMaxLength(64).IsRequired();
        b.HasIndex(c => c.Hash).IsUnique();
    }
}

public class EquipamentoVisaoConfiguration : IEntityTypeConfiguration<EquipamentoVisao>
{
    public void Configure(EntityTypeBuilder<EquipamentoVisao> b)
    {
        // É pelo código que a leitura encontra o equipamento: não pode repetir no cadastro.
        b.Property(e => e.Codigo).HasMaxLength(LimitesEquipamentoVisao.TamanhoMaximoCodigo).IsRequired();
        b.HasIndex(e => e.Codigo).IsUnique();

        b.Property(e => e.Nome).HasMaxLength(LimitesEquipamentoVisao.TamanhoMaximoNome);
        b.Property(e => e.EnderecoSistema).HasMaxLength(LimitesEquipamentoVisao.TamanhoMaximoEndereco);
        b.Property(e => e.ChaveSistema).HasMaxLength(LimitesEquipamentoVisao.TamanhoMaximoChave);

        b.HasOne(e => e.MaquinaLinha).WithMany()
            .HasForeignKey(e => e.MaquinaLinhaId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class LeituraVisaoConfiguration : IEntityTypeConfiguration<LeituraVisao>
{
    public void Configure(EntityTypeBuilder<LeituraVisao> b)
    {
        // O id vem do sistema de visão; o banco nunca gera.
        b.Property(l => l.Id).ValueGeneratedNever();
        b.Property(l => l.Contadores).IsRequired();

        b.HasOne(l => l.EquipamentoVisao).WithMany()
            .HasForeignKey(l => l.EquipamentoVisaoId)
            .OnDelete(DeleteBehavior.Cascade);

        // Última leitura e leituras de um período, por equipamento.
        b.HasIndex(l => new { l.EquipamentoVisaoId, l.Horario });
    }
}
