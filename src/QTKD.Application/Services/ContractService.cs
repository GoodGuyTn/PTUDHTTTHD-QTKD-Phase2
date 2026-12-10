using QTKD.Application.Abstractions;
using QTKD.Application.Dtos;
using QTKD.Application.Exceptions;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;

namespace QTKD.Application.Services;

/// <summary>
/// Nghiệp vụ Contract: tạo, xem, sửa (CTR-01), đính kèm tệp, gửi trình duyệt (US03, CTR-02, CTR-03).
/// Mọi kiểm tra chạy TRƯỚC khi gọi SaveChanges; lỗi thì không có gì được lưu.
/// </summary>
public class ContractService(
    IContractRepository contracts,
    ICustomerRepository customers,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IContractService
{
    public const int IdempotencyKeyMaxLength = 100;

    public async Task<IReadOnlyList<ContractDto>> GetAllAsync(CancellationToken ct = default)
        => (await contracts.GetAllAsync(ct)).Select(c => c.ToDto()).ToList();

    public async Task<ContractDto> GetByIdAsync(int id, CancellationToken ct = default)
        => (await FindAsync(id, ct)).ToDto();

    public async Task<ContractDto> CreateAsync(SaveContractRequest request, CancellationToken ct = default)
    {
        var data = await ValidateAsync(request, excludeId: null, ct);

        // Hợp đồng mới luôn ở Draft (giá trị mặc định của entity), client không chọn được trạng thái.
        var contract = new Contract
        {
            ContractNo = data.ContractNo,
            CustomerId = data.Customer.Id,
            Customer = data.Customer,
            StartDate = data.StartDate,
            EndDate = data.EndDate,
            ServiceTerms = data.ServiceTerms
        };

        contracts.Add(contract);
        await unitOfWork.SaveChangesAsync(ct);
        return contract.ToDto();
    }

    public async Task<ContractDto> UpdateAsync(int id, SaveContractRequest request, CancellationToken ct = default)
    {
        var contract = await FindAsync(id, ct);
        contract.EnsureEditable();   // CTR-01: kiểm trạng thái trước, sai trạng thái → 409 dù dữ liệu đúng hay sai

        var data = await ValidateAsync(request, excludeId: id, ct);
        contract.UpdateDetails(data.ContractNo, data.Customer.Id, data.StartDate, data.EndDate, data.ServiceTerms);
        contract.Customer = data.Customer;

        await unitOfWork.SaveChangesAsync(ct);
        return contract.ToDto();
    }

    public async Task<AttachmentDto> AddAttachmentAsync(int id, AddAttachmentRequest request, CancellationToken ct = default)
    {
        var contract = await FindAsync(id, ct);
        contract.EnsureEditable();   // CTR-01

        var errors = new ValidationErrors();
        var fileName = request.FileName?.Trim() ?? string.Empty;
        var documentType = request.DocumentType?.Trim() ?? string.Empty;
        if (fileName.Length is 0 or > 255) errors.Add("FileName", "Tên tệp là bắt buộc, tối đa 255 ký tự.");
        if (documentType.Length is 0 or > 50) errors.Add("DocumentType", "Loại tài liệu là bắt buộc, tối đa 50 ký tự.");
        errors.ThrowIfAny();

        var attachment = contract.AddAttachment(fileName, documentType, UtcNowForDb());
        await unitOfWork.SaveChangesAsync(ct);
        return new AttachmentDto(attachment.Id, attachment.FileName, attachment.DocumentType, attachment.UploadedAt);
    }

    public async Task<SubmitContractResponse> SubmitAsync(int id, SubmitContractRequest request, string? actorRole,
        string? idempotencyKey, CancellationToken ct = default)
    {
        // AC01: chỉ nhân viên kinh doanh được gửi; không có quyền → 403, không đổi gì.
        EnsureRole(actorRole, ActorRoles.Sales, "gửi hợp đồng trình duyệt");

        idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (idempotencyKey is { Length: > IdempotencyKeyMaxLength })
            new ValidationErrors().Add("Idempotency-Key", $"Tối đa {IdempotencyKeyMaxLength} ký tự.").ThrowIfAny();

        // AC05: client gửi lại cùng Idempotency-Key (bấm 2 lần, mạng chập chờn retry)
        // → trả lại đúng kết quả lần đầu, KHÔNG tạo thêm ApprovalRequest.
        if (idempotencyKey is not null && await TryReplayAsync(id, idempotencyKey, ct) is { } replay)
            return replay;

        var contract = await FindAsync(id, ct);
        var now = UtcNowForDb();
        // "Hôm nay" theo múi giờ của TimeProvider (không phụ thuộc múi giờ máy chạy).
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        try
        {
            // Domain kiểm: Draft (AC02 → 409), CTR-02 (AC03 → 400), rồi mới đổi PendingApproval (AC04, CTR-03).
            var approval = contract.Submit(today, now, request.Comment?.Trim(), idempotencyKey);

            // Lưu Contract + ApprovalRequest trong một transaction. Nếu có request submit khác chen vào
            // cùng lúc thì concurrency token (xmin) / unique index sẽ chặn → ConflictException (409).
            await unitOfWork.SaveChangesAsync(ct);

            return new SubmitContractResponse(contract.Id, contract.Status.ToString(), approval.Id, approval.SubmittedAt);
        }
        catch (Exception ex) when (idempotencyKey is not null
            && ex is ConflictException or BusinessRuleException { RuleCode: "US03-AC02" })
        {
            // Lỗi tìm thấy ở tuần 07 (TC08c): nhiều request CÙNG key đến đồng thời, request thua cuộc đua
            // bị 409 thay vì nhận lại kết quả. Request thắng đã lưu ApprovalRequest với key này
            // → tra lại theo key và trả đúng kết quả đó. Không tìm thấy thì giữ nguyên lỗi 409.
            var raced = await TryReplayAsync(id, idempotencyKey, ct);
            if (raced is null) throw;
            return raced;
        }
    }

    public async Task<ContractDto> ApproveAsync(int id, ApproveContractRequest request, string? actorRole,
        CancellationToken ct = default)
    {
        EnsureRole(actorRole, ActorRoles.Approver, "duyệt hợp đồng");

        var contract = await FindAsync(id, ct);
        contract.Approve(UtcNowForDb(), request.Comment?.Trim());   // CTR-03
        await unitOfWork.SaveChangesAsync(ct);
        return contract.ToDto();
    }

    // ------------------------------------------------------------------

    private async Task<Contract> FindAsync(int id, CancellationToken ct)
        => await contracts.GetByIdAsync(id, ct)
           ?? throw new NotFoundException($"Không tìm thấy hợp đồng có Id = {id}.");

    /// <summary>
    /// Kết quả của lần submit đã thực hiện với Idempotency-Key này, hoặc null nếu key chưa dùng.
    /// Key đã dùng cho hợp đồng khác → 409 (hoặc 404 nếu hợp đồng {id} không tồn tại).
    /// </summary>
    private async Task<SubmitContractResponse?> TryReplayAsync(int id, string idempotencyKey, CancellationToken ct)
    {
        var previous = await contracts.GetApprovalByIdempotencyKeyAsync(idempotencyKey, ct);
        if (previous is null) return null;

        if (previous.ContractId != id)
        {
            await FindAsync(id, ct);
            throw new ConflictException("Idempotency-Key này đã được dùng cho một hợp đồng khác.");
        }

        // Trả lại đúng kết quả của lần submit đầu tiên (lúc đó hợp đồng vừa sang PendingApproval).
        return new SubmitContractResponse(id, nameof(ContractStatus.PendingApproval), previous.Id, previous.SubmittedAt);
    }

    /// <summary>
    /// Thời điểm hiện tại (UTC) làm tròn xuống micro giây — độ chính xác của kiểu timestamp PostgreSQL.
    /// Lỗi tìm thấy ở tuần 07 (TC08a): .NET giữ 7 chữ số thập phân (100 ns), DB chỉ lưu 6, nên giá trị
    /// trả về ngay lúc submit khác giá trị đọc lại từ DB khi gửi lại cùng Idempotency-Key.
    /// </summary>
    private DateTime UtcNowForDb()
    {
        var ticks = clock.GetUtcNow().UtcTicks;
        return new DateTime(ticks - ticks % 10, DateTimeKind.Utc);   // 1 micro giây = 10 ticks
    }

    private static void EnsureRole(string? actorRole, string requiredRole, string action)
    {
        if (!string.Equals(actorRole?.Trim(), requiredRole, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException(
                $"Chỉ vai trò '{requiredRole}' mới được {action}. Gửi header X-User-Role: {requiredRole} (mô phỏng phân quyền).");
    }

    private sealed record ValidContractData(
        string ContractNo, Customer Customer, DateOnly StartDate, DateOnly EndDate, string? ServiceTerms);

    /// <summary>
    /// Kiểm tra dữ liệu tạo/sửa: số hợp đồng bắt buộc + không trùng, Customer tồn tại và Active,
    /// có đủ ngày và EndDate ≥ StartDate. Gom tất cả lỗi rồi trả 400 một lần.
    /// </summary>
    private async Task<ValidContractData> ValidateAsync(SaveContractRequest request, int? excludeId, CancellationToken ct)
    {
        var errors = new ValidationErrors();

        var contractNo = request.ContractNo?.Trim() ?? string.Empty;
        if (contractNo.Length == 0)
            errors.Add("ContractNo", "Số hợp đồng là bắt buộc.");
        else if (contractNo.Length > Contract.ContractNoMaxLength)
            errors.Add("ContractNo", $"Số hợp đồng tối đa {Contract.ContractNoMaxLength} ký tự.");

        Customer? customer = null;
        if (request.CustomerId is null)
            errors.Add("CustomerId", "Khách hàng là bắt buộc.");
        else
        {
            customer = await customers.GetByIdAsync(request.CustomerId.Value, ct);
            if (customer is null)
                errors.Add("CustomerId", $"Không tồn tại khách hàng có Id = {request.CustomerId}.");
            else if (!customer.IsActive)
                errors.Add("CustomerId", $"Khách hàng '{customer.Name}' đang {customer.Status}, không được lập hợp đồng.");
        }

        if (request.StartDate is null) errors.Add("StartDate", "Ngày bắt đầu là bắt buộc.");
        if (request.EndDate is null) errors.Add("EndDate", "Ngày kết thúc là bắt buộc.");
        if (request.StartDate is { } start && request.EndDate is { } end)
            Contract.ValidateDates(start, end, errors);

        var serviceTerms = string.IsNullOrWhiteSpace(request.ServiceTerms) ? null : request.ServiceTerms.Trim();
        if (serviceTerms is { Length: > Contract.ServiceTermsMaxLength })
            errors.Add("ServiceTerms", $"Điều khoản dịch vụ tối đa {Contract.ServiceTermsMaxLength} ký tự.");

        errors.ThrowIfAny();

        // Kiểm trùng ở Service để trả thông báo rõ ràng; unique index ở DB vẫn chặn trường hợp
        // hai request tạo cùng số hợp đồng một lúc (UnitOfWork đổi lỗi đó thành 409).
        if (await contracts.ContractNoExistsAsync(contractNo, excludeId, ct))
            throw new ConflictException($"Số hợp đồng '{contractNo}' đã tồn tại.");

        return new ValidContractData(contractNo, customer!, request.StartDate!.Value, request.EndDate!.Value, serviceTerms);
    }
}
