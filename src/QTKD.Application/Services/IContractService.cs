using QTKD.Application.Dtos;

namespace QTKD.Application.Services;

public interface IContractService
{
    Task<IReadOnlyList<ContractDto>> GetAllAsync(CancellationToken ct = default);
    Task<ContractDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ContractDto> CreateAsync(SaveContractRequest request, CancellationToken ct = default);
    Task<ContractDto> UpdateAsync(int id, SaveContractRequest request, CancellationToken ct = default);
    Task<AttachmentDto> AddAttachmentAsync(int id, AddAttachmentRequest request, CancellationToken ct = default);

    /// <summary>US03 — gửi hợp đồng trình duyệt.</summary>
    Task<SubmitContractResponse> SubmitAsync(int id, SubmitContractRequest request, string? actorRole,
        string? idempotencyKey, CancellationToken ct = default);

    /// <summary>Mô phỏng bước duyệt (để minh hoạ CTR-03), không phải quy trình Approval đầy đủ.</summary>
    Task<ContractDto> ApproveAsync(int id, ApproveContractRequest request, string? actorRole, CancellationToken ct = default);
}
