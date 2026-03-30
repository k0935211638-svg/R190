namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Unified operation result. Replaces ActionResult, ErrorCode, and exception-based patterns.
    /// </summary>
    public class Result
    {
        public bool IsSuccess { get; }
        public string Error { get; }

        protected Result(bool isSuccess, string error)
        {
            IsSuccess = isSuccess;
            Error = error;
        }

        public static Result Success() => new Result(true, null);
        public static Result Failure(string error) => new Result(false, error);
        public static Result<T> Success<T>(T value) => new Result<T>(value, true, null);
        public static Result<T> Failure<T>(string error) => new Result<T>(default, false, error);
    }

    /// <summary>
    /// Unified operation result with value.
    /// </summary>
    public class Result<T> : Result
    {
        public T Value { get; }

        internal Result(T value, bool isSuccess, string error)
            : base(isSuccess, error)
        {
            Value = value;
        }

        public static Result<T> Success(T value) => new Result<T>(value, true, null);
        public static new Result<T> Failure(string error) => new Result<T>(default, false, error);
    }
}
