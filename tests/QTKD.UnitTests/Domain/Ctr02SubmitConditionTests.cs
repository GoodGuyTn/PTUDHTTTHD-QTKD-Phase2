using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;

namespace QTKD.UnitTests.Domain;

/// <summary>
/// CTR-02: chỉ Submit khi khách hàng hợp lệ, thời gian hiệu lực hợp lệ và có nội dung/tệp bắt buộc.
/// Thiếu điều kiện nào → ValidationException liệt kê điều kiện đó, hợp đồng không đổi.
/// </summary>
public class Ctr02SubmitConditionTests
{
    [Fact]
    public void Submit_khi_du_dieu_kien_thi_sang_PendingApproval_va_tao_1_ApprovalRequest()
    {
        var contract = TestData.ValidDraft();

        var approval = contract.Submit(TestData.Today, TestData.Now, "Gửi duyệt", "key-1");

        Assert.Equal(ContractStatus.PendingApproval, contract.Status);
        Assert.Equal(TestData.Now, contract.SubmittedAt);
        Assert.Single(contract.ApprovalRequests);
        Assert.Equal(ApprovalStatus.Pending, approval.Status);
        Assert.Equal("key-1", approval.IdempotencyKey);
    }

    [Fact]
    public void GetSubmitViolations_khi_du_dieu_kien_thi_khong_co_loi()
    {
        Assert.False(TestData.ValidDraft().GetSubmitViolations(TestData.Today).HasErrors);
    }

    /// <summary>Mỗi dòng: một cách làm hỏng hợp đồng → trường lỗi mong đợi.</summary>
    public static TheoryData<string, Action<Contract>, string> MissingConditions => new()
    {
        { "thiếu điều khoản", c => c.ServiceTerms = "   ", "ServiceTerms" },
        { "không có tệp đính kèm", c => c.Attachments.Clear(), "Attachments" },
        { "khách hàng Inactive", c => c.Customer!.Status = CustomerStatus.Inactive, "CustomerId" },
        { "chưa nạp/không có khách hàng", c => c.Customer = null, "CustomerId" },
        { "ngày kết thúc trước ngày bắt đầu", c => c.EndDate = c.StartDate.AddDays(-1), "EndDate" },
        { "hợp đồng đã hết hạn", c => { c.StartDate = new DateOnly(2025, 1, 1); c.EndDate = new DateOnly(2025, 12, 31); }, "EndDate" },
    };

    [Theory]
    [MemberData(nameof(MissingConditions))]
    public void Submit_khi_thieu_mot_dieu_kien_thi_bi_tu_choi_va_van_Draft(string _, Action<Contract> breakIt, string expectedField)
    {
        var contract = TestData.ValidDraft();
        breakIt(contract);

        var ex = Assert.Throws<ValidationException>(() => contract.Submit(TestData.Today, TestData.Now, null, null));

        Assert.Contains(expectedField, ex.Errors.Keys);
        Assert.Equal(ContractStatus.Draft, contract.Status);
        Assert.Null(contract.SubmittedAt);
        Assert.Empty(contract.ApprovalRequests);
    }

    [Fact]
    public void Submit_khi_thieu_nhieu_dieu_kien_thi_liet_ke_tat_ca()
    {
        var contract = TestData.ValidDraft();
        contract.ServiceTerms = null;
        contract.Attachments.Clear();
        contract.Customer!.Status = CustomerStatus.Inactive;

        var ex = Assert.Throws<ValidationException>(() => contract.Submit(TestData.Today, TestData.Now, null, null));

        Assert.Equal(new[] { "Attachments", "CustomerId", "ServiceTerms" }, ex.Errors.Keys.Order().ToArray());
    }

    [Fact]
    public void Submit_hop_dong_het_han_dung_hom_nay_van_hop_le()
    {
        var contract = TestData.ValidDraft();
        contract.EndDate = TestData.Today;   // còn hiệu lực đến hết hôm nay

        contract.Submit(TestData.Today, TestData.Now, null, null);

        Assert.Equal(ContractStatus.PendingApproval, contract.Status);
    }
}
