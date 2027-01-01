using AiSandBox.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal static class EnemyAmountMapping
{
    /// <summary>The same two columns in every table. The value of a fixed number is saved too.</summary>
    public static void HasEnemyAmountColumns(this ComplexPropertyBuilder<EnemyAmount> amount)
    {
        amount.Property(item => item.Way).HasColumnName("enemy_way");
        amount.Property(item => item.Value).HasColumnName("enemy_value").HasPrecision(4, 2);
    }
}
