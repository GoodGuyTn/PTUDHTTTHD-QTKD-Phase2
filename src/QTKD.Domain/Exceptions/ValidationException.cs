namespace QTKD.Domain.Exceptions;

/// <summary>
/// Dữ liệu không hợp lệ (thiếu trường bắt buộc, sai ngày, CTR-02 chưa đạt...).
/// Errors: tên trường → danh sách thông báo lỗi. API trả 400 kèm danh sách này.
/// </summary>
public class ValidationException(IReadOnlyDictionary<string, string[]> errors, string? message = null)
    : DomainException(message ?? "Dữ liệu không hợp lệ.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
