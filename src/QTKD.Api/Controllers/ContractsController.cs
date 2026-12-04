using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Dtos;
using QTKD.Application.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/contracts")]
[Produces("application/json")]
public class ContractsController(IContractService contractService) : ControllerBase
{
    /// <summary>Danh sách hợp đồng.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ContractDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await contractService.GetAllAsync(ct));

    /// <summary>Xem chi tiết một hợp đồng theo Id. Không tồn tại → 404.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ContractDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => Ok(await contractService.GetByIdAsync(id, ct));

    /// <summary>Tạo hợp đồng mới (luôn ở trạng thái Draft).</summary>
    [HttpPost]
    [ProducesResponseType<ContractDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(SaveContractRequest request, CancellationToken ct)
    {
        var created = await contractService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Sửa hợp đồng — chỉ khi Draft/RevisionRequested (CTR-01), nếu không → 409.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ContractDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, SaveContractRequest request, CancellationToken ct)
        => Ok(await contractService.UpdateAsync(id, request, ct));

    /// <summary>Thêm tệp/hạng mục nội dung (metadata) cho hợp đồng — cũng chịu CTR-01.</summary>
    [HttpPost("{id:int}/attachments")]
    [ProducesResponseType<AttachmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddAttachment(int id, AddAttachmentRequest request, CancellationToken ct)
    {
        var attachment = await contractService.AddAttachmentAsync(id, request, ct);
        return CreatedAtAction(nameof(GetById), new { id }, attachment);
    }

    /// <summary>
    /// US03 — gửi hợp đồng trình duyệt. Header X-User-Role: Sales (mô phỏng phân quyền);
    /// Idempotency-Key (tuỳ chọn) để gửi lại an toàn.
    /// 200 → PendingApproval · 400 CTR-02 chưa đạt · 403 không có quyền · 404 · 409 sai trạng thái.
    /// </summary>
    [HttpPost("{id:int}/submit")]
    [ProducesResponseType<SubmitContractResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Submit(
        int id,
        [FromBody] SubmitContractRequest? request,
        [FromHeader(Name = "X-User-Role")] string? userRole,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
        => Ok(await contractService.SubmitAsync(id, request ?? new SubmitContractRequest(null), userRole, idempotencyKey, ct));

    /// <summary>
    /// MÔ PHỎNG người duyệt chấp thuận (header X-User-Role: Approver). Dùng để minh hoạ CTR-03:
    /// hợp đồng Draft gọi approve → 409, phải submit trước.
    /// </summary>
    [HttpPost("{id:int}/approve")]
    [ProducesResponseType<ContractDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        int id,
        [FromBody] ApproveContractRequest? request,
        [FromHeader(Name = "X-User-Role")] string? userRole,
        CancellationToken ct)
        => Ok(await contractService.ApproveAsync(id, request ?? new ApproveContractRequest(null), userRole, ct));
}
