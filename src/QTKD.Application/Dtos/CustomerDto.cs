namespace QTKD.Application.Dtos;

/// <summary>Dữ liệu khách hàng trả về cho client (không lộ entity ra ngoài API).</summary>
public record CustomerDto(int Id, string Name, string Status);

/// <summary>
/// Body tạo/sửa khách hàng. Các trường để nullable để Service tự kiểm tra
/// và trả về đầy đủ danh sách lỗi (thay vì lỗi đọc JSON).
/// </summary>
public record SaveCustomerRequest(string? Name, string? Status);
