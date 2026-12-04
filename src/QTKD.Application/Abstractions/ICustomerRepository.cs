using QTKD.Domain.Entities;

namespace QTKD.Application.Abstractions;

/// <summary>
/// Hợp đồng truy cập dữ liệu Customer. Tầng Application chỉ biết interface này;
/// cài đặt bằng EF Core nằm ở QTKD.Infrastructure.
/// </summary>
public interface ICustomerRepository
{
    Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Lấy khách hàng (được theo dõi thay đổi để sửa rồi lưu). Null nếu không có.</summary>
    Task<Customer?> GetByIdAsync(int id, CancellationToken ct = default);

    void Add(Customer customer);
}
