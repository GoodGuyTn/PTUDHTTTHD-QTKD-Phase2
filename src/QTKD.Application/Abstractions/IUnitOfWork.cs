namespace QTKD.Application.Abstractions;

/// <summary>
/// Lưu mọi thay đổi của một request trong một lần (một transaction).
/// Cài đặt ở Infrastructure chuyển lỗi trùng khoá/ghi đè đồng thời thành ConflictException.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct = default);
}
