namespace QTKD.Application.Exceptions;

/// <summary>Xung đột dữ liệu: trùng số hợp đồng, trùng mã dịch vụ, hai request ghi đè nhau... → 409.</summary>
public class ConflictException(string message) : Exception(message);
