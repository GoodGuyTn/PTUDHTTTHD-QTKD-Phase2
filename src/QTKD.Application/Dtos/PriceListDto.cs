namespace QTKD.Application.Dtos;

public record PriceListDto(int Id, string Name, DateOnly EffectiveDate, IReadOnlyList<PriceItemDto> Items);

public record PriceItemDto(int PriceListId, string ServiceCode, decimal UnitPrice);

public record CreatePriceListRequest(string? Name, DateOnly? EffectiveDate);

public record CreatePriceItemRequest(string? ServiceCode, decimal? UnitPrice);
