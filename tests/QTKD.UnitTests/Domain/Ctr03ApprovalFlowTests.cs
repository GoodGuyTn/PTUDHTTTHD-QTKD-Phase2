using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;

namespace QTKD.UnitTests.Domain;

/// <summary>CTR-03: không được chuyển thẳng Draft → Approved; hợp đồng phải qua PendingApproval.</summary>
public class Ctr03ApprovalFlowTests
{
    [Fact]
    public void Approve_hop_dong_Draft_thi_bi_tu_choi_va_van_Draft()
    {
        var contract = TestData.ValidDraft();

        var ex = Assert.Throws<BusinessRuleException>(() => contract.Approve(TestData.Now, "Duyệt luôn"));

        Assert.Equal("CTR-03", ex.RuleCode);
        Assert.Equal(ContractStatus.Draft, contract.Status);
    }

    [Fact]
    public void Submit_roi_Approve_thi_moi_sang_Approved()
    {
        var contract = TestData.ValidDraft();
        var approval = contract.Submit(TestData.Today, TestData.Now, null, null);

        contract.Approve(TestData.Now.AddHours(1), "Đồng ý");

        Assert.Equal(ContractStatus.Approved, contract.Status);
        Assert.Equal(ApprovalStatus.Approved, approval.Status);
        Assert.Equal("Đồng ý", approval.DecisionComment);
    }

    [Fact]
    public void Submit_thanh_cong_chi_sang_PendingApproval_khong_bao_gio_Approved()
    {
        var contract = TestData.ValidDraft();

        contract.Submit(TestData.Today, TestData.Now, null, null);

        Assert.Equal(ContractStatus.PendingApproval, contract.Status);
        Assert.NotEqual(ContractStatus.Approved, contract.Status);
    }

    [Theory]
    [InlineData(ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Approved)]
    [InlineData(ContractStatus.RevisionRequested)]
    [InlineData(ContractStatus.Rejected)]
    public void Submit_khi_khong_phai_Draft_thi_bi_tu_choi_khong_tao_them_ApprovalRequest(ContractStatus status)
    {
        var contract = TestData.ValidDraft();
        contract.Status = status;

        var ex = Assert.Throws<BusinessRuleException>(() => contract.Submit(TestData.Today, TestData.Now, null, null));

        Assert.Equal("US03-AC02", ex.RuleCode);
        Assert.Equal(status, contract.Status);
        Assert.Empty(contract.ApprovalRequests);
    }
}
