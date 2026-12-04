namespace QTKD.Domain.Exceptions;

/// <summary>
/// Vi phạm quy tắc nghiệp vụ về trạng thái (ví dụ CTR-01, CTR-03, sai trạng thái khi submit).
/// API trả 409 Conflict kèm mã quy tắc để client biết vì sao bị từ chối.
/// </summary>
public class BusinessRuleException(string ruleCode, string message) : DomainException(message)
{
    public string RuleCode { get; } = ruleCode;
}
