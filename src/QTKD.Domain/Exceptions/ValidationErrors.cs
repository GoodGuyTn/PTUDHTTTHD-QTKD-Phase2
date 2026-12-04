namespace QTKD.Domain.Exceptions;

/// <summary>Gom nhiều lỗi theo tên trường rồi ném một ValidationException duy nhất.</summary>
public class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = new();

    public bool HasErrors => _errors.Count > 0;

    public ValidationErrors Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list))
            _errors[field] = list = [];
        list.Add(message);
        return this;
    }

    public IReadOnlyDictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());

    /// <summary>Có lỗi thì ném ValidationException, không có thì thôi.</summary>
    public void ThrowIfAny(string? message = null)
    {
        if (HasErrors) throw new ValidationException(ToDictionary(), message);
    }
}
