using QTKD.Application.Dtos;

namespace QTKD.Application.Services;

public interface IPriceListService
{
    Task<IReadOnlyList<PriceListDto>> GetAllAsync(CancellationToken ct = default);
    Task<PriceListDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<PriceItemDto>> GetItemsAsync(int priceListId, CancellationToken ct = default);
    Task<PriceItemDto> AddItemAsync(int priceListId, CreatePriceItemRequest request, CancellationToken ct = default);
}
