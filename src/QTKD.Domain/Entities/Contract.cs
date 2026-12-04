using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;

namespace QTKD.Domain.Entities;

/// <summary>
/// Hợp đồng dịch vụ (ví dụ: HD-2026-018).
/// Các quy tắc CTR-01, CTR-02, CTR-03 được kiểm tra ngay trong entity này để mọi nơi
/// thay đổi hợp đồng (API, test...) đều phải đi qua cùng một chỗ kiểm tra.
/// </summary>
public class Contract
{
    public const int ContractNoMaxLength = 50;
    public const int ServiceTermsMaxLength = 4000;

    public int Id { get; set; }

    /// <summary>Số hợp đồng, duy nhất trong hệ thống.</summary>
    public string ContractNo { get; set; } = string.Empty;

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    /// <summary>Ngày bắt đầu hiệu lực (chỉ lưu ngày, không lưu giờ).</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Ngày kết thúc hiệu lực.</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Nội dung/điều khoản dịch vụ — một phần "nội dung bắt buộc" của CTR-02 (giả định).</summary>
    public string? ServiceTerms { get; set; }

    /// <summary>Hợp đồng mới tạo luôn ở trạng thái Draft.</summary>
    public ContractStatus Status { get; set; } = ContractStatus.Draft;

    /// <summary>Thời điểm gửi trình duyệt gần nhất (null nếu chưa gửi).</summary>
    public DateTime? SubmittedAt { get; set; }

    /// <summary>
    /// Concurrency token: ánh xạ sang cột hệ thống xmin của PostgreSQL.
    /// Hai request cùng sửa/submit một hợp đồng → request lưu sau bị từ chối (409).
    /// </summary>
    public uint Version { get; set; }

    public ICollection<ContractAttachment> Attachments { get; set; } = new List<ContractAttachment>();
    public ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();

    // ------------------------------------------------------------------
    // CTR-01: chỉ được chỉnh sửa hợp đồng ở Draft hoặc RevisionRequested.
    // ------------------------------------------------------------------
    public bool IsEditable => Status is ContractStatus.Draft or ContractStatus.RevisionRequested;

    public void EnsureEditable()
    {
        if (!IsEditable)
            throw new BusinessRuleException("CTR-01",
                $"Chỉ được sửa hợp đồng ở trạng thái Draft hoặc RevisionRequested. Hợp đồng {ContractNo} đang ở trạng thái {Status}.");
    }

    /// <summary>Kiểm tra ngày khi tạo/sửa: ngày kết thúc không được trước ngày bắt đầu.</summary>
    public static void ValidateDates(DateOnly startDate, DateOnly endDate, ValidationErrors errors)
    {
        if (endDate < startDate)
            errors.Add(nameof(EndDate), "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");
    }

    /// <summary>Sửa thông tin hợp đồng (CTR-01). Không cho đổi Status qua đường này (CTR-03).</summary>
    public void UpdateDetails(string contractNo, int customerId, DateOnly startDate, DateOnly endDate, string? serviceTerms)
    {
        EnsureEditable();

        var errors = new ValidationErrors();
        ValidateDates(startDate, endDate, errors);
        errors.ThrowIfAny();

        ContractNo = contractNo;
        CustomerId = customerId;
        StartDate = startDate;
        EndDate = endDate;
        ServiceTerms = serviceTerms;
    }

    /// <summary>Thêm tệp/hạng mục nội dung. Đây cũng là "sửa hợp đồng" nên phải qua CTR-01.</summary>
    public ContractAttachment AddAttachment(string fileName, string documentType, DateTime uploadedAt)
    {
        EnsureEditable();
        var attachment = new ContractAttachment
        {
            FileName = fileName,
            DocumentType = documentType,
            UploadedAt = uploadedAt
        };
        Attachments.Add(attachment);
        return attachment;
    }

    // ------------------------------------------------------------------
    // CTR-02: chỉ được Submit khi khách hàng hợp lệ, thời gian hiệu lực hợp lệ
    // và có nội dung/tệp bắt buộc. Trả về TOÀN BỘ điều kiện chưa đạt (US03-AC03).
    // Yêu cầu Customer và Attachments đã được nạp.
    // ------------------------------------------------------------------
    public ValidationErrors GetSubmitViolations(DateOnly today)
    {
        var errors = new ValidationErrors();

        if (Customer is null)
            errors.Add(nameof(CustomerId), "Hợp đồng chưa gắn với khách hàng hợp lệ.");
        else if (!Customer.IsActive)
            errors.Add(nameof(CustomerId), $"Khách hàng '{Customer.Name}' đang ở trạng thái {Customer.Status}, không được gửi hợp đồng.");

        ValidateDates(StartDate, EndDate, errors);
        if (EndDate < today)
            errors.Add(nameof(EndDate), $"Hợp đồng đã hết hiệu lực (ngày kết thúc {EndDate:dd/MM/yyyy} trước ngày hiện tại).");

        if (string.IsNullOrWhiteSpace(ServiceTerms))
            errors.Add(nameof(ServiceTerms), "Thiếu nội dung điều khoản dịch vụ (ServiceTerms).");

        if (Attachments.Count == 0)
            errors.Add(nameof(Attachments), "Cần ít nhất một tệp đính kèm bắt buộc (ví dụ bản hợp đồng).");

        return errors;
    }

    /// <summary>
    /// US03: gửi hợp đồng trình duyệt. Thứ tự kiểm tra:
    /// 1) phải đang Draft (sai trạng thái → 409, AC02); 2) CTR-02 (thiếu điều kiện → 400, AC03).
    /// Chỉ khi hợp lệ mới đổi sang PendingApproval và tạo đúng 1 ApprovalRequest (AC04, CTR-03).
    /// Nếu ném exception thì entity chưa bị thay đổi gì.
    /// </summary>
    public ApprovalRequest Submit(DateOnly today, DateTime submittedAt, string? comment, string? idempotencyKey)
    {
        if (Status != ContractStatus.Draft)
            throw new BusinessRuleException("US03-AC02",
                $"Chỉ hợp đồng ở trạng thái Draft mới được gửi trình duyệt. Hợp đồng {ContractNo} đang ở trạng thái {Status}.");

        GetSubmitViolations(today).ThrowIfAny("Hợp đồng chưa đủ điều kiện gửi trình duyệt (CTR-02).");

        var request = new ApprovalRequest
        {
            Status = ApprovalStatus.Pending,
            Comment = comment,
            IdempotencyKey = idempotencyKey,
            SubmittedAt = submittedAt
        };
        ApprovalRequests.Add(request);

        // CTR-03: submit chỉ đưa hợp đồng sang PendingApproval, không bao giờ sang Approved.
        Status = ContractStatus.PendingApproval;
        SubmittedAt = submittedAt;
        return request;
    }

    // ------------------------------------------------------------------
    // CTR-03: không được chuyển thẳng Draft → Approved; phải qua PendingApproval.
    // ------------------------------------------------------------------
    /// <summary>Mô phỏng người duyệt chấp thuận (chưa phải quy trình Approval đầy đủ).</summary>
    public void Approve(DateTime decidedAt, string? comment)
    {
        if (Status != ContractStatus.PendingApproval)
            throw new BusinessRuleException("CTR-03",
                $"Chỉ hợp đồng đang PendingApproval mới được duyệt. Hợp đồng {ContractNo} đang ở trạng thái {Status}; " +
                "không được chuyển thẳng sang Approved mà phải gửi trình duyệt trước.");

        var pending = ApprovalRequests.SingleOrDefault(a => a.Status == ApprovalStatus.Pending)
            ?? throw new BusinessRuleException("CTR-03", "Không tìm thấy yêu cầu phê duyệt đang chờ của hợp đồng này.");

        pending.Status = ApprovalStatus.Approved;
        pending.DecidedAt = decidedAt;
        pending.DecisionComment = comment;
        Status = ContractStatus.Approved;
    }
}
