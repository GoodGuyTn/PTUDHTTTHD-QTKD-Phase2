using QTKD.Domain.Enums;

namespace QTKD.Domain.Entities;

/// <summary>
/// Mô phỏng "approval instance" của US03-AC04: mỗi lần submit thành công tạo đúng 1 bản ghi.
/// DB có unique index để mỗi Contract chỉ có tối đa 1 yêu cầu Pending (AC05).
/// </summary>
public class ApprovalRequest
{
    public int Id { get; set; }
    public int ContractId { get; set; }
    public Contract? Contract { get; set; }

    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;

    /// <summary>Giá trị header Idempotency-Key client gửi kèm (nếu có), duy nhất toàn hệ thống.</summary>
    public string? IdempotencyKey { get; set; }

    public string? Comment { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionComment { get; set; }
}
