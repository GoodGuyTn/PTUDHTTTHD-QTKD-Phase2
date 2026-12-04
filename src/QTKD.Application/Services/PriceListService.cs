using QTKD.Application.Abstractions;
using QTKD.Application.Dtos;
using QTKD.Application.Exceptions;
using QTKD.Domain.Entities;
using QTKD.Domain.Exceptions;

namespace QTKD.Application.Services;

/// <summary>Nghiệp vụ bảng giá: tạo/xem PriceList, thêm/xem PriceItem.</summary>
public class PriceListService(IPriceListRepository priceLists, IUnitOfWork unitOfWork) : IPriceListService
{
    public async Task<IReadOnlyList<PriceListDto>> GetAllAsync(CancellationToken ct = default)
        => (await priceLists.GetAllAsync(ct)).Select(p => p.ToDto()).ToList();

    public async Task<PriceListDto> GetByIdAsync(int id, CancellationToken ct = default)
        => (await FindAsync(id, ct)).ToDto();

    public async Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken ct = default)
    {
        var errors = new ValidationErrors();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 200) errors.Add("Name", "Tên bảng giá là bắt buộc, tối đa 200 ký tự.");
        if (request.EffectiveDate is null) errors.Add("EffectiveDate", "Ngày hiệu lực là bắt buộc.");
        errors.ThrowIfAny();

        var priceList = new PriceList { Name = name, EffectiveDate = request.EffectiveDate!.Value };
        priceLists.Add(priceList);
        await unitOfWork.SaveChangesAsync(ct);
        return priceList.ToDto();
    }

    public async Task<IReadOnlyList<PriceItemDto>> GetItemsAsync(int priceListId, CancellationToken ct = default)
        => (await FindAsync(priceListId, ct)).ToDto().Items;

    /// <summary>
    /// Thêm dòng giá vào đúng bảng giá {priceListId} (bảng giá phải tồn tại → liên kết đúng).
    /// Đơn giá phải &gt; 0; mã dịch vụ không trùng trong cùng bảng giá.
    /// </summary>
    public async Task<PriceItemDto> AddItemAsync(int priceListId, CreatePriceItemRequest request, CancellationToken ct = default)
    {
        var priceList = await FindAsync(priceListId, ct);

        var errors = new ValidationErrors();
        var serviceCode = request.ServiceCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (serviceCode.Length is 0 or > 50) errors.Add("ServiceCode", "Mã dịch vụ là bắt buộc, tối đa 50 ký tự.");
        if (request.UnitPrice is null) errors.Add("UnitPrice", "Đơn giá là bắt buộc.");
        else if (request.UnitPrice <= 0) errors.Add("UnitPrice", "Đơn giá phải lớn hơn 0.");
        else if (decimal.Round(request.UnitPrice.Value, 2) != request.UnitPrice.Value)
            errors.Add("UnitPrice", "Đơn giá tối đa 2 chữ số thập phân.");
        else if (request.UnitPrice >= 10_000_000_000_000_000m)
            errors.Add("UnitPrice", "Đơn giá vượt quá giới hạn cho phép.");
        errors.ThrowIfAny();

        if (priceList.Items.Any(i => i.ServiceCode == serviceCode))
            throw new ConflictException($"Mã dịch vụ '{serviceCode}' đã có trong bảng giá {priceList.Name}.");

        var item = new PriceItem { PriceListId = priceList.Id, ServiceCode = serviceCode, UnitPrice = request.UnitPrice!.Value };
        priceList.Items.Add(item);
        await unitOfWork.SaveChangesAsync(ct);
        return item.ToDto();
    }

    private async Task<PriceList> FindAsync(int id, CancellationToken ct)
        => await priceLists.GetByIdAsync(id, ct)
           ?? throw new NotFoundException($"Không tìm thấy bảng giá có Id = {id}.");
}
