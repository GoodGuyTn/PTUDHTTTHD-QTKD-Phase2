using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.UnitTests;

/// <summary>Dữ liệu dựng sẵn cho test, bám theo ví dụ Công ty Minh Phát / HD-2026-018.</summary>
internal static class TestData
{
    /// <summary>"Hôm nay" cố định cho mọi test để kết quả không phụ thuộc ngày chạy.</summary>
    public static readonly DateOnly Today = new(2026, 12, 10);
    public static readonly DateTime Now = new(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc);

    public static Customer ActiveCustomer(int id = 1) =>
        new() { Id = id, Name = "Công ty Minh Phát", Status = CustomerStatus.Active };

    /// <summary>Hợp đồng Draft đủ điều kiện CTR-02 (có khách hàng Active, ngày hợp lệ, điều khoản, 1 tệp).</summary>
    public static Contract ValidDraft(Customer? customer = null)
    {
        customer ??= ActiveCustomer();
        var contract = new Contract
        {
            Id = 1,
            ContractNo = "HD-2026-018",
            CustomerId = customer.Id,
            Customer = customer,
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2027, 9, 30),
            ServiceTerms = "Xếp dỡ và lưu bãi container (Port Services).",
            Status = ContractStatus.Draft
        };
        contract.Attachments.Add(new ContractAttachment
        {
            Id = 1, ContractId = 1, FileName = "HD-2026-018_scan.pdf", DocumentType = "SignedContract", UploadedAt = Now
        });
        return contract;
    }
}
