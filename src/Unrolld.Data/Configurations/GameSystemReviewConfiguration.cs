using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unrolld.Data.Entities;

namespace Unrolld.Data.Configurations;

public class GameSystemReviewConfiguration : IEntityTypeConfiguration<GameSystemReview>
{
    public void Configure(EntityTypeBuilder<GameSystemReview> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("CK_GameSystemReviews_Score", "\"Score\" BETWEEN 1 AND 5"));
        builder.Property(r => r.Body).HasMaxLength(2000);

        builder.HasOne(r => r.GameSystem)
            .WithMany()
            .HasForeignKey(r => r.GameSystemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => new { r.GameSystemId, r.UserId })
            .HasDatabaseName("IX_GameSystemReviews_GameSystemId_UserId")
            .IsUnique();
    }
}
