namespace AiSandBox.SharedKernel;

/// <summary>Base of all failures raised by the product. The code identifies the failure to API clients.</summary>
public abstract class AppException : Exception
{
    protected AppException(string code, string? message = null, Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    public string Code { get; }
}
