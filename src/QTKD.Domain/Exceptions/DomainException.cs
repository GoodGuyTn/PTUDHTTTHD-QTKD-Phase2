namespace QTKD.Domain.Exceptions;

/// <summary>Lớp gốc cho các lỗi nghiệp vụ phát sinh từ tầng Domain.</summary>
public abstract class DomainException(string message) : Exception(message);
