using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;

namespace QTKD.UnitTests.Domain;

/// <summary>CTR-01: chỉ được chỉnh sửa hợp đồng ở trạng thái Draft hoặc RevisionRequested.</summary>
public class Ctr01EditRuleTests
{
    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.RevisionRequested)]
    public void UpdateDetails_khi_Draft_hoac_RevisionRequested_thi_cap_nhat_duoc(ContractStatus status)
    {
        var contract = TestData.ValidDraft();
        contract.Status = status;

        contract.UpdateDetails("HD-2026-018A", 1, new DateOnly(2026, 11, 1), new DateOnly(2027, 10, 31), "Điều khoản mới");

        Assert.Equal("HD-2026-018A", contract.ContractNo);
        Assert.Equal(new DateOnly(2027, 10, 31), contract.EndDate);
        Assert.Equal("Điều khoản mới", contract.ServiceTerms);
        Assert.Equal(status, contract.Status);   // sửa nội dung không đổi trạng thái
    }

    [Theory]
    [InlineData(ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Approved)]
    [InlineData(ContractStatus.Active)]
    [InlineData(ContractStatus.Rejected)]
    public void UpdateDetails_khi_trang_thai_khac_thi_bi_tu_choi_va_du_lieu_giu_nguyen(ContractStatus status)
    {
        var contract = TestData.ValidDraft();
        contract.Status = status;

        var ex = Assert.Throws<BusinessRuleException>(() =>
            contract.UpdateDetails("HD-SUA", 1, new DateOnly(2026, 11, 1), new DateOnly(2028, 1, 1), "Sửa"));

        Assert.Equal("CTR-01", ex.RuleCode);
        Assert.Equal("HD-2026-018", contract.ContractNo);
        Assert.Equal(new DateOnly(2027, 9, 30), contract.EndDate);
        Assert.Equal(status, contract.Status);
    }

    [Fact]
    public void AddAttachment_khi_PendingApproval_thi_bi_tu_choi()
    {
        var contract = TestData.ValidDraft();
        contract.Status = ContractStatus.PendingApproval;

        var ex = Assert.Throws<BusinessRuleException>(() => contract.AddAttachment("phu-luc.pdf", "PriceAppendix", TestData.Now));

        Assert.Equal("CTR-01", ex.RuleCode);
        Assert.Single(contract.Attachments);
    }

    [Fact]
    public void UpdateDetails_ngay_ket_thuc_truoc_ngay_bat_dau_thi_bao_loi_EndDate()
    {
        var contract = TestData.ValidDraft();

        var ex = Assert.Throws<ValidationException>(() =>
            contract.UpdateDetails("HD-2026-018", 1, new DateOnly(2027, 1, 1), new DateOnly(2026, 12, 31), null));

        Assert.Contains("EndDate", ex.Errors.Keys);
        Assert.Equal(new DateOnly(2026, 10, 1), contract.StartDate);   // không đổi
    }
}
