using QTKD.Domain.Entities;

namespace QTKD.Application.Dtos;

/// <summary>Chuyển entity → DTO (viết tay, không dùng thư viện mapping cho dễ đọc).</summary>
internal static class Mapping
{
    public static CustomerDto ToDto(this Customer c) => new(c.Id, c.Name, c.Status.ToString());

    public static ContractDto ToDto(this Contract c) => new(
        c.Id,
        c.ContractNo,
        c.CustomerId,
        c.Customer?.Name ?? string.Empty,
        c.StartDate,
        c.EndDate,
        c.ServiceTerms,
        c.Status.ToString(),
        c.SubmittedAt,
        c.Attachments.OrderBy(a => a.Id)
            .Select(a => new AttachmentDto(a.Id, a.FileName, a.DocumentType, a.UploadedAt))
            .ToList());

    public static PriceListDto ToDto(this PriceList p) => new(
        p.Id,
        p.Name,
        p.EffectiveDate,
        p.Items.OrderBy(i => i.ServiceCode).Select(i => i.ToDto()).ToList());

    public static PriceItemDto ToDto(this PriceItem i) => new(i.PriceListId, i.ServiceCode, i.UnitPrice);
}
