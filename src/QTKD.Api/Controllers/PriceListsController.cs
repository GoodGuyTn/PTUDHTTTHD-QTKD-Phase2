using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Dtos;
using QTKD.Application.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/price-lists")]
[Produces("application/json")]
public class PriceListsController(IPriceListService priceListService) : ControllerBase
{
    /// <summary>Danh sách bảng giá (kèm các dòng giá).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PriceListDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await priceListService.GetAllAsync(ct));

    /// <summary>Xem một bảng giá.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => Ok(await priceListService.GetByIdAsync(id, ct));

    /// <summary>Tạo bảng giá.</summary>
    [HttpPost]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreatePriceListRequest request, CancellationToken ct)
    {
        var created = await priceListService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Xem các dòng giá của một bảng giá.</summary>
    [HttpGet("{id:int}/items")]
    [ProducesResponseType<IReadOnlyList<PriceItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetItems(int id, CancellationToken ct)
        => Ok(await priceListService.GetItemsAsync(id, ct));

    /// <summary>Thêm dòng giá. Đơn giá &gt; 0; mã dịch vụ không trùng trong bảng giá (409).</summary>
    [HttpPost("{id:int}/items")]
    [ProducesResponseType<PriceItemDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddItem(int id, CreatePriceItemRequest request, CancellationToken ct)
    {
        var item = await priceListService.AddItemAsync(id, request, ct);
        return CreatedAtAction(nameof(GetById), new { id }, item);
    }
}
