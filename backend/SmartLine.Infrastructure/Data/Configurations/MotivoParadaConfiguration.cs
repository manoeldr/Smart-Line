using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartLine.Core.Entities.Global;

namespace SmartLine.Infrastructure.Data.Configurations;

/// <summary>
/// Motivo de parada: os da máquina somem com ela (cascata); os planejados não têm máquina
/// (MaquinaId nulo) e valem para a instalação inteira.
/// </summary>
public class MotivoParadaConfiguration : IEntityTypeConfiguration<MotivoParada>
{
    public void Configure(EntityTypeBuilder<MotivoParada> b)
    {
        b.HasOne(m => m.Maquina).WithMany(m => m.MotivosParada)
            .HasForeignKey(m => m.MaquinaId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(m => new { m.Tipo, m.Ativo });
    }
}
