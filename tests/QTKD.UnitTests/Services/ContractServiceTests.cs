using Microsoft.Extensions.Time.Testing;
using QTKD.Application.Dtos;
using QTKD.Application.Exceptions;
using QTKD.Application.Services;
using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;
using QTKD.UnitTests.Fakes;

namespace QTKD.UnitTests.Services;

public class ContractServiceTests
{
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly InMemoryContractRepository _contracts = new();
    private readonly FakeUnitOfWork _uow;
    // Đồng hồ giả: luôn là 10/12/2026 10:00 giờ Việt Nam.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly ContractService _service;

    public ContractServiceTests()
    {
        _uow = new FakeUnitOfWork(_contracts);
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "ICT", "ICT"));
        _service = new ContractService(_contracts, _customers, _uow, _clock);

        var customer = TestData.ActiveCustomer();
        _customers.Items.Add(customer);
        _contracts.Items.Add(TestData.ValidDraft(customer));
    }

    private static SaveContractRequest Request(string? no = "HD-2026-018", int? customerId = 1, string? terms = "Điều khoản") =>
        new(no, customerId, new DateOnly(2026, 10, 1), new DateOnly(2027, 9, 30), terms);

    [Fact]
    public async Task Tao_Contract_luon_o_Draft()
    {
        var dto = await _service.CreateAsync(Request(no: "HD-2026-031"));

        Assert.Equal("Draft", dto.Status);
        Assert.Equal(2, _contracts.Items.Count);
    }

    [Fact]
    public async Task Tao_Contract_trung_so_hop_dong_thi_409()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(Request(no: "HD-2026-018")));
        Assert.Single(_contracts.Items);
    }

    [Fact]
    public async Task Tao_Contract_voi_khach_hang_khong_ton_tai_thi_bao_loi_CustomerId()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => _service.CreateAsync(Request(no: "HD-X", customerId: 999)));
        Assert.Contains("CustomerId", ex.Errors.Keys);
    }

    [Fact]
    public async Task Sua_Contract_Draft_thi_thanh_cong()   // TC03 (mức unit)
    {
        var dto = await _service.UpdateAsync(1, Request(terms: "Điều khoản đã sửa"));

        Assert.Equal("Điều khoản đã sửa", dto.ServiceTerms);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task Sua_Contract_PendingApproval_thi_409_va_khong_luu()   // TC04 (mức unit)
    {
        _contracts.Items[0].Status = ContractStatus.PendingApproval;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.UpdateAsync(1, Request(terms: "Sửa lén")));

        Assert.Equal("CTR-01", ex.RuleCode);
        Assert.Equal("Xếp dỡ và lưu bãi container (Port Services).", _contracts.Items[0].ServiceTerms);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Theory]   // US03-AC01
    [InlineData(null)]
    [InlineData("Approver")]
    public async Task Submit_khong_phai_Sales_thi_403_va_khong_doi(string? role)
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => _service.SubmitAsync(1, new(null), role, null));

        Assert.Equal(ContractStatus.Draft, _contracts.Items[0].Status);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task Submit_hop_le_thi_PendingApproval_va_co_approvalId()   // TC06 (mức unit)
    {
        var result = await _service.SubmitAsync(1, new("Gửi duyệt"), "Sales", "key-1");

        Assert.Equal("PendingApproval", result.Status);
        Assert.True(result.ApprovalId > 0);
        Assert.Equal(TestData.Now, result.SubmittedAt);
    }

    [Fact]
    public async Task Submit_lap_cung_IdempotencyKey_thi_tra_lai_ket_qua_cu()   // TC08 (mức unit)
    {
        var first = await _service.SubmitAsync(1, new(null), "Sales", "key-1");
        var second = await _service.SubmitAsync(1, new(null), "sales", "key-1");

        Assert.Equal(first, second);
        Assert.Single(_contracts.Items[0].ApprovalRequests);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task SubmittedAt_duoc_lam_tron_xuong_micro_giay_nhu_PostgreSQL()   // Lỗi 1 (tuần 07)
    {
        _clock.SetUtcNow(new DateTimeOffset(TestData.Now).AddTicks(17));   // 1,7 micro giây lẻ

        var result = await _service.SubmitAsync(1, new(null), "Sales", "key-1");

        Assert.Equal(TestData.Now.AddTicks(10), result.SubmittedAt);   // bỏ phần dưới 1 micro giây
        Assert.Equal(result.SubmittedAt, _contracts.Items[0].SubmittedAt);
    }

    [Fact]
    public async Task Thua_cuoc_dua_cung_IdempotencyKey_thi_tra_ket_qua_cua_request_thang()   // Lỗi 2 (tuần 07)
    {
        var service = new ContractService(_contracts, _customers, new LosingRaceUnitOfWork(_contracts, "key-1", 1), _clock);

        var result = await service.SubmitAsync(1, new(null), "Sales", "key-1");

        Assert.Equal(42, result.ApprovalId);   // approvalId của request thắng, không phải 409
        Assert.Equal("PendingApproval", result.Status);
    }

    [Fact]
    public async Task Thua_cuoc_dua_khong_co_IdempotencyKey_thi_van_409()
    {
        var service = new ContractService(_contracts, _customers, new LosingRaceUnitOfWork(_contracts, null, 1), _clock);

        await Assert.ThrowsAsync<ConflictException>(() => service.SubmitAsync(1, new(null), "Sales", null));
    }

    [Fact]
    public async Task IdempotencyKey_da_dung_cho_hop_dong_khac_thi_409()
    {
        _contracts.CommittedElsewhere.Add(new() { Id = 7, ContractId = 99, IdempotencyKey = "key-x", SubmittedAt = TestData.Now });

        await Assert.ThrowsAsync<ConflictException>(() => _service.SubmitAsync(1, new(null), "Sales", "key-x"));
        Assert.Equal(ContractStatus.Draft, _contracts.Items[0].Status);
    }

    [Fact]
    public async Task IdempotencyKey_da_dung_nhung_hop_dong_khong_ton_tai_thi_404()
    {
        _contracts.CommittedElsewhere.Add(new() { Id = 7, ContractId = 1, IdempotencyKey = "key-x", SubmittedAt = TestData.Now });

        await Assert.ThrowsAsync<NotFoundException>(() => _service.SubmitAsync(555, new(null), "Sales", "key-x"));
    }

    [Fact]
    public async Task Ngay_hom_nay_tinh_theo_mui_gio_cua_TimeProvider()
    {
        // 17:30 UTC ngày 30/09/2027 = 00:30 ngày 01/10/2027 giờ Việt Nam → hợp đồng (hết hạn 30/09/2027) đã hết hạn.
        _clock.SetUtcNow(new DateTimeOffset(2027, 9, 30, 17, 30, 0, TimeSpan.Zero));

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _service.SubmitAsync(1, new(null), "Sales", null));

        Assert.Contains("EndDate", ex.Errors.Keys);
    }
}
