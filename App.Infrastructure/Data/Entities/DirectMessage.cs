using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Data.Entities;

public sealed class DirectMessage
{
    public long Id { get; set; }
    public int SenderId { get; set; }
    public int RecipientId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public bool DeletedBySender { get; set; }
    public bool DeletedByRecipient { get; set; }
}

public sealed class DirectMessageConfiguration : IEntityTypeConfiguration<DirectMessage>
{
    public void Configure(EntityTypeBuilder<DirectMessage> entity)
    {
        entity.ToTable("DirectMessages", "dbo");
        entity.HasKey(message => message.Id);
        entity.Property(message => message.Content).HasMaxLength(2000).IsRequired();
        entity.HasIndex(message => new { message.SenderId, message.RecipientId, message.Id });
        entity.HasIndex(message => new { message.RecipientId, message.SenderId, message.Id });
        entity.HasOne<User>().WithMany().HasForeignKey(message => message.SenderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(message => message.RecipientId).OnDelete(DeleteBehavior.Restrict);
    }
}
