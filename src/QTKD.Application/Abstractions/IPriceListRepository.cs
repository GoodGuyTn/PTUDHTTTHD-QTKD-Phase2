using QTKD.Domain.Entities;

namespace QTKD.Application.Abstractions;

public interface IPriceListRepository
{
    Task<IReadOnlyList<PriceList>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Lấy bảng giá kèm các dòng giá. Null nếu không có.</summary>
    Task<PriceList?> GetByIdAsync(int id, CancellationToken ct = default);

    void Add(PriceList priceList);
}
