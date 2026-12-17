using Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

public class ErrorConfiguration : IEntityTypeConfiguration<Error>
{
    public void Configure(EntityTypeBuilder<Error> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.ExceptionType)
            .IsRequired();

        builder.Property(e => e.RequestPath)
            .HasMaxLength(500);

        builder.Property(e => e.TraceId)
            .HasMaxLength(100);

        builder.Property(e => e.OccurredAtUtc)
            .IsRequired();
    }
}
