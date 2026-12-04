namespace QTKD.Application.Dtos;

/// <summary>Chi tiết hợp đồng, kèm tên khách hàng và tệp đính kèm để client không phải gọi thêm API.</summary>
public record ContractDto(
    int Id,
    string ContractNo,
    int CustomerId,
    string CustomerName,
    DateOnly StartDate,
    DateOnly EndDate,
    string? ServiceTerms,
    string Status,
    DateTime? SubmittedAt,
    IReadOnlyList<AttachmentDto> Attachments);

public record AttachmentDto(int Id, string FileName, string DocumentType, DateTime UploadedAt);

/// <summary>Body tạo/sửa hợp đồng. Không có Status: trạng thái chỉ đổi qua submit/approve (CTR-03).</summary>
public record SaveContractRequest(
    string? ContractNo,
    int? CustomerId,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string? ServiceTerms);

/// <summary>Thông tin tệp đính kèm (tuần 06 chỉ lưu metadata, chưa upload tệp thật).</summary>
public record AddAttachmentRequest(string? FileName, string? DocumentType);

/// <summary>Body của POST /api/contracts/{id}/submit (theo API đề xuất ở Phase 1).</summary>
public record SubmitContractRequest(string? Comment);

/// <summary>Kết quả submit thành công (US03-AC04).</summary>
public record SubmitContractResponse(int ContractId, string Status, int ApprovalId, DateTime SubmittedAt);

/// <summary>Body của endpoint mô phỏng duyệt.</summary>
public record ApproveContractRequest(string? Comment);
