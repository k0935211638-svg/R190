namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Error code category.
    /// </summary>
    public enum ErrorCategory
    {
        None = 0,
        Communication,
        Motion,
        IO,
        Workflow,
        Device,
        System,
        Custom = 100
    }

    /// <summary>
    /// Structured error code with category, numeric code, and message.
    /// </summary>
    public class ErrorCode
    {
        public ErrorCategory Category { get; }
        public int Code { get; }
        public string Message { get; }

        public ErrorCode(ErrorCategory category, int code, string message)
        {
            Category = category;
            Code = code;
            Message = message;
        }

        public override string ToString()
        {
            return string.Format("[{0}:{1}] {2}", Category, Code, Message);
        }

        public override bool Equals(object obj)
        {
            if (obj is ErrorCode other)
                return Category == other.Category && Code == other.Code;
            return false;
        }

        public override int GetHashCode()
        {
            return Category.GetHashCode() ^ Code.GetHashCode();
        }
    }
}
