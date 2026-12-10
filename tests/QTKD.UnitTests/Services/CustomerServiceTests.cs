using QTKD.Application.Dtos;
using QTKD.Application.Services;
using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;
using QTKD.UnitTests.Fakes;

namespace QTKD.UnitTests.Services;

public class CustomerServiceTests
{
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly FakeUnitOfWork _uow = new();
    private CustomerService Service => new(_customers, _uow);

    [Fact]
    public async Task Tao_Customer_hop_le_thi_luu_va_mac_dinh_Active()   // TC01 (mức unit)
    {
        var dto = await Service.CreateAsync(new SaveCustomerRequest("  Công ty TNHH Hải Long  ", null));

        Assert.Equal("Công ty TNHH Hải Long", dto.Name);   // đã trim
        Assert.Equal("Active", dto.Status);
        Assert.Single(_customers.Items);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Theory]   // TC02 (mức unit)
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Tao_Customer_thieu_ten_thi_bi_tu_choi_va_khong_luu(string? name)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(new SaveCustomerRequest(name, null)));

        Assert.Contains("Name", ex.Errors.Keys);
        Assert.Empty(_customers.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("1")]
    public async Task Tao_Customer_trang_thai_sai_thi_bao_loi_Status(string status)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            Service.CreateAsync(new SaveCustomerRequest("Công ty A", status)));

        Assert.Contains("Status", ex.Errors.Keys);
    }

    [Fact]
    public async Task Sua_Customer_khong_gui_Status_thi_giu_nguyen_Inactive()
    {
        _customers.Items.Add(new() { Id = 3, Name = "Công ty CP Vận tải Sao Mai", Status = CustomerStatus.Inactive });

        var dto = await Service.UpdateAsync(3, new SaveCustomerRequest("Sao Mai (đổi tên)", null));

        Assert.Equal("Inactive", dto.Status);
    }
}
