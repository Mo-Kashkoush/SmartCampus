namespace SmartCampus.Shared.Validation;

public sealed class ValidationResult
{
    private readonly Dictionary<string, string> _errors = new(StringComparer.OrdinalIgnoreCase);

    public bool IsValid => _errors.Count == 0;
    public IReadOnlyDictionary<string, string> Errors => _errors;

    public string Summary => string.Join(Environment.NewLine, _errors.Values.Distinct(StringComparer.OrdinalIgnoreCase));

    public void Add(string field, string message)
    {
        if (!_errors.ContainsKey(field))
        {
            _errors[field] = message;
        }
    }

    public void AddRange(ValidationResult other)
    {
        foreach (var pair in other.Errors)
        {
            Add(pair.Key, pair.Value);
        }
    }
}
