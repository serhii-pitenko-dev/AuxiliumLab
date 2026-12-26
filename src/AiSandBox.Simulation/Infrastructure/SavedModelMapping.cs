using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SavedModelMapping : IEntityTypeConfiguration<SavedModel>
{
    public void Configure(EntityTypeBuilder<SavedModel> builder)
    {
        builder.ToTable("trained_models");
        builder.HasKey(model => new { model.TrainingId, model.Side });
        builder.HasOne<Training>()
            .WithMany()
            .HasForeignKey(model => model.TrainingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Named one by one, because EF Core does not find properties without a setter.
        builder.Property(model => model.TrainingId).HasColumnName("training_id").ValueGeneratedNever();
        builder.Property(model => model.Side).HasColumnName("side").ValueGeneratedNever();
        builder.Property(model => model.Stage).HasColumnName("stage");
        builder.Property(model => model.InputVersion).HasColumnName("input_version");
        builder.Property(model => model.Onnx).HasColumnName("onnx");
    }
}
