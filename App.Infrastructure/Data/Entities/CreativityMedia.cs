using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Data.Entities;

public sealed class CreativityMedia
{
    public int CreativityId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public byte[] Content { get; set; } = [];
}

public sealed class CreativityMediaConfiguration : IEntityTypeConfiguration<CreativityMedia>
{
    public void Configure(EntityTypeBuilder<CreativityMedia> entity)
    {
        entity.ToTable("CreativityMedia", "dbo");
        entity.HasKey(x => x.CreativityId);
        entity.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        entity.Property(x => x.Content).IsRequired();
        entity.HasOne<Creativity>().WithOne().HasForeignKey<CreativityMedia>(x => x.CreativityId).OnDelete(DeleteBehavior.Cascade);
    }
}
