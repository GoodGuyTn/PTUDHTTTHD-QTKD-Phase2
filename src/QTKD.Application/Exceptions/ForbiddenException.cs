namespace QTKD.Application.Exceptions;

/// <summary>Người gọi không có quyền thực hiện thao tác (US03-AC01) → 403.</summary>
public class ForbiddenException(string message) : Exception(message);
