namespace CreatorFlow.Services.Exceptions;

/// <summary>Ném ra khi dữ liệu Content nhập vào không hợp lệ (thiếu tiêu đề, quá dài, ...).</summary>
public class ContentValidationException : Exception
{
    public string? Code { get; }

    public ContentValidationException(string message, string? code = null) : base(message)
    {
        Code = code;
    }
}
