using QTKD.Application.Abstractions;
using QTKD.Domain.Entities;

namespace QTKD.UnitTests.Fakes;

// Repository giả lưu trong bộ nhớ: Service được test mà không cần PostgreSQL.
// GetByIdAsync trả về đúng đối tượng đang lưu (giống EF Core tracking).

internal sealed class InMemoryCustomerRepository : ICustomerRepository
{
    public List<Customer> Items { get; } = [];

    public Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Customer>>(Items.OrderBy(c => c.Id).ToList());

    public Task<Customer?> GetByIdAsync(int id, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public void Add(Customer customer)
    {
        customer.Id = Items.Count == 0 ? 100 : Items.Max(c => c.Id) + 1;
        Items.Add(customer);
    }
}

internal sealed class InMemoryContractRepository : IContractRepository
{
    public List<Contract> Items { get; } = [];

    /// <summary>ApprovalRequest do một request KHÁC đã lưu vào DB (dùng để mô phỏng cuộc đua).</summary>
    public List<ApprovalRequest> CommittedElsewhere { get; } = [];

    public Task<IReadOnlyList<Contract>> GetAllAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Contract>>(Items.ToList());

    public Task<Contract?> GetByIdAsync(int id, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public Task<bool> ContractNoExistsAsync(string contractNo, int? excludeId = null, CancellationToken ct = default)
        => Task.FromResult(Items.Any(c => c.ContractNo == contractNo && c.Id != excludeId));

    public Task<ApprovalRequest?> GetApprovalByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default)
        => Task.FromResult(CommittedElsewhere.FirstOrDefault(a => a.IdempotencyKey == idempotencyKey)
            ?? Items.SelectMany(c => c.ApprovalRequests).FirstOrDefault(a => a.IdempotencyKey == idempotencyKey && a.Id != 0));

    public void Add(Contract contract)
    {
        contract.Id = Items.Count == 0 ? 100 : Items.Max(c => c.Id) + 1;
        Items.Add(contract);
    }
}

/// <summary>
/// Mô phỏng thua cuộc đua: ngay trước khi request này lưu, một request khác cùng key đã lưu xong
/// (ApprovalRequest Id = 42) → DB chặn (xmin / unique index) → ConflictException.
/// </summary>
internal sealed class LosingRaceUnitOfWork(InMemoryContractRepository contracts, string? winnerKey, int winnerContractId)
    : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        if (winnerKey is not null)
            contracts.CommittedElsewhere.Add(new ApprovalRequest
            {
                Id = 42, ContractId = winnerContractId, IdempotencyKey = winnerKey,
                SubmittedAt = new DateTime(2026, 12, 10, 2, 59, 59, DateTimeKind.Utc)
            });
        throw new QTKD.Application.Exceptions.ConflictException("Dữ liệu vừa được thay đổi bởi một yêu cầu khác.");
    }
}

/// <summary>"Lưu" = gán Id cho ApprovalRequest mới và đếm số lần gọi SaveChanges.</summary>
internal sealed class FakeUnitOfWork(InMemoryContractRepository? contracts = null) : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCount++;
        if (contracts is not null)
        {
            var nextId = 1;
            foreach (var approval in contracts.Items.SelectMany(c => c.ApprovalRequests))
            {
                if (approval.Id == 0) approval.Id = nextId;
                nextId = Math.Max(nextId, approval.Id) + 1;
                approval.ContractId = contracts.Items.First(c => c.ApprovalRequests.Contains(approval)).Id;
            }
        }
        return Task.CompletedTask;
    }
}
