using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Persistence.Configurations;

public class ApprovalRequestConfiguration : IEntityTypeConfiguration<ApprovalRequest>
{
    public void Configure(EntityTypeBuilder<ApprovalRequest> builder)
    {
        builder.ToTable("ApprovalRequests");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.IdempotencyKey).HasMaxLength(100);
        builder.Property(a => a.Comment).HasMaxLength(1000);
        builder.Property(a => a.DecisionComment).HasMaxLength(1000);

        // US03-AC05 ở mức DB: mỗi hợp đồng chỉ có TỐI ĐA 1 yêu cầu đang Pending
        // (partial unique index). Dù hai request submit chạy song song cũng không tạo được 2 bản ghi.
        builder.HasIndex(a => a.ContractId)
               .IsUnique()
               .HasFilter("\"Status\" = 'Pending'")
               .HasDatabaseName("UX_ApprovalRequests_Contract_Pending");

        // Cùng một Idempotency-Key không thể tạo 2 yêu cầu (NULL thì không bị ràng buộc).
        builder.HasIndex(a => a.IdempotencyKey).IsUnique();

        builder.HasOne(a => a.Contract)
               .WithMany(c => c.ApprovalRequests)
               .HasForeignKey(a => a.ContractId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
