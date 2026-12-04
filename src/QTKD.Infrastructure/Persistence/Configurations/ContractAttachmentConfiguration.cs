using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Persistence.Configurations;

public class ContractAttachmentConfiguration : IEntityTypeConfiguration<ContractAttachment>
{
    public void Configure(EntityTypeBuilder<ContractAttachment> builder)
    {
        builder.ToTable("ContractAttachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.FileName).IsRequired().HasMaxLength(255);
        builder.Property(a => a.DocumentType).IsRequired().HasMaxLength(50);

        builder.HasOne(a => a.Contract)
               .WithMany(c => c.Attachments)
               .HasForeignKey(a => a.ContractId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
