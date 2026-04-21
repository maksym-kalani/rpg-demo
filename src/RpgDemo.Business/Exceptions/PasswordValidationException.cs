namespace RpgDemo.Business.Exceptions;

public class PasswordValidationException(IEnumerable<string> errors)
    : Exception("Password validation failed.")
{
    public IReadOnlyList<string> Errors { get; } = errors.ToList().AsReadOnly();
}