using QTKD.Application.Abstractions;
using QTKD.Application.Dtos;
using QTKD.Application.Exceptions;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Exceptions;

namespace QTKD.Application.Services;

/// <summary>Nghiệp vụ Customer: xem danh sách/chi tiết, tạo, cập nhật.</summary>
public class CustomerService(ICustomerRepository customers, IUnitOfWork unitOfWork) : ICustomerService
{
    public async Task<IReadOnlyList<CustomerDto>> GetAllAsync(CancellationToken ct = default)
    {
        var list = await customers.GetAllAsync(ct);
        return list.Select(c => c.ToDto()).ToList();
    }

    public async Task<CustomerDto> GetByIdAsync(int id, CancellationToken ct = default)
        => (await FindAsync(id, ct)).ToDto();

    public async Task<CustomerDto> CreateAsync(SaveCustomerRequest request, CancellationToken ct = default)
    {
        var (name, status) = Validate(request);
        var customer = new Customer { Name = name, Status = status ?? CustomerStatus.Active };

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(ct);
        return customer.ToDto();
    }

    public async Task<CustomerDto> UpdateAsync(int id, SaveCustomerRequest request, CancellationToken ct = default)
    {
        var customer = await FindAsync(id, ct);
        var (name, status) = Validate(request);

        customer.Name = name;
        // Không gửi Status khi sửa → giữ nguyên trạng thái cũ (tránh vô tình kích hoạt lại khách hàng Inactive).
        customer.Status = status ?? customer.Status;
        await unitOfWork.SaveChangesAsync(ct);
        return customer.ToDto();
    }

    private async Task<Customer> FindAsync(int id, CancellationToken ct)
        => await customers.GetByIdAsync(id, ct)
           ?? throw new NotFoundException($"Không tìm thấy khách hàng có Id = {id}.");

    /// <summary>
    /// Tên bắt buộc (không rỗng, tối đa 200 ký tự). Status nếu gửi thì phải là Active hoặc Inactive;
    /// không gửi → null (tạo mới: Active; cập nhật: giữ nguyên).
    /// </summary>
    private static (string Name, CustomerStatus? Status) Validate(SaveCustomerRequest request)
    {
        var errors = new ValidationErrors();
        var name = request.Name?.Trim() ?? string.Empty;

        if (name.Length == 0)
            errors.Add("Name", "Tên khách hàng là bắt buộc.");
        else if (name.Length > Customer.NameMaxLength)
            errors.Add("Name", $"Tên khách hàng tối đa {Customer.NameMaxLength} ký tự.");

        CustomerStatus? status = null;
        if (request.Status is not null)
        {
            if (Enum.TryParse(request.Status.Trim(), ignoreCase: true, out CustomerStatus parsed)
                && Enum.IsDefined(parsed) && !char.IsDigit(request.Status.Trim()[0]))
                status = parsed;
            else
                errors.Add("Status", "Trạng thái khách hàng chỉ nhận Active hoặc Inactive.");
        }

        errors.ThrowIfAny();
        return (name, status);
    }
}
