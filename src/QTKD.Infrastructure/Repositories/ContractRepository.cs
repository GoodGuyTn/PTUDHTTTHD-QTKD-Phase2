using Microsoft.EntityFrameworkCore;
using QTKD.Application.Abstractions;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public class ContractRepository(QtkdDbContext db) : IContractRepository
{
    public async Task<IReadOnlyList<Contract>> GetAllAsync(CancellationToken ct = default) =>
        await db.Contracts.AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.Attachments)
            .OrderBy(c => c.Id)
            .AsSplitQuery()
            .ToListAsync(ct);

    public Task<Contract?> GetByIdAsync(int id, CancellationToken ct = default) =>
        // Có theo dõi thay đổi (tracking) để Service sửa entity rồi SaveChanges.
        db.Contracts
            .Include(c => c.Customer)          // CTR-02: khách hàng hợp lệ
            .Include(c => c.Attachments)       // CTR-02: tệp bắt buộc
            .Include(c => c.ApprovalRequests)  // CTR-03: yêu cầu phê duyệt đang chờ
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> ContractNoExistsAsync(string contractNo, int? excludeId = null, CancellationToken ct = default) =>
        db.Contracts.AnyAsync(c => c.ContractNo == contractNo && (excludeId == null || c.Id != excludeId), ct);

    public Task<ApprovalRequest?> GetApprovalByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default) =>
        db.ApprovalRequests.AsNoTracking().FirstOrDefaultAsync(a => a.IdempotencyKey == idempotencyKey, ct);

    public void Add(Contract contract) => db.Contracts.Add(contract);
}
