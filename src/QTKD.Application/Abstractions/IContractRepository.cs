using QTKD.Domain.Entities;

namespace QTKD.Application.Abstractions;

public interface IContractRepository
{
    Task<IReadOnlyList<Contract>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Lấy hợp đồng theo Id kèm Customer, Attachments, ApprovalRequests (đủ dữ liệu để kiểm CTR-01..03).
    /// Trả về null nếu không có.
    /// </summary>
    Task<Contract?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Số hợp đồng đã tồn tại chưa (bỏ qua hợp đồng có Id = excludeId khi sửa).</summary>
    Task<bool> ContractNoExistsAsync(string contractNo, int? excludeId = null, CancellationToken ct = default);

    /// <summary>Tìm yêu cầu phê duyệt đã tạo với Idempotency-Key này (để trả lại kết quả cũ).</summary>
    Task<ApprovalRequest?> GetApprovalByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);

    void Add(Contract contract);
}
