namespace Unrolld.Business.Configuration;

public sealed class OperationLoggingOptions
{
    public bool IncludeDetails { get; set; }

    internal object? Mask<T>(T value) => IncludeDetails ? value : "[REDACTED]";
}
