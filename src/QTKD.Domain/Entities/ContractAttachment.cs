namespace QTKD.Domain.Entities;

/// <summary>
/// Tệp/hạng mục nội dung đính kèm hợp đồng (bản scan hợp đồng, phụ lục giá...).
/// Phiên bản tuần 06 chỉ lưu thông tin mô tả tệp (metadata), chưa lưu nội dung tệp thật.
/// </summary>
public class ContractAttachment
{
    public int Id { get; set; }
    public int ContractId { get; set; }
    public Contract? Contract { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>Loại tài liệu, ví dụ "SignedContract", "PriceAppendix".</summary>
    public string DocumentType { get; set; } = string.Empty;

    public DateTime UploadedAt { get; set; }
}
