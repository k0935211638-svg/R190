using System;

namespace IndustrialAutomation.Domain.ValueObjects;

public class ActionResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public object? Data { get; set; }
    public DateTime ExecutedAt { get; set; } = DateTime.Now;
    public TimeSpan Duration { get; set; }

    public static ActionResult Success(string message = "", object? data = null)
    {
        return new ActionResult
        {
            IsSuccess = true,
            Message = message,
            Data = data
        };
    }

    public static ActionResult Failure(string message, object? data = null)
    {
        return new ActionResult
        {
            IsSuccess = false,
            Message = message,
            Data = data
        };
    }
}

public class ActionResult<T> : ActionResult
{
    public new T? Data { get; set; }

    public static ActionResult<T> Success(T data, string message = "")
    {
        return new ActionResult<T>
        {
            IsSuccess = true,
            Message = message,
            Data = data
        };
    }

    public static new ActionResult<T> Failure(string message)
    {
        return new ActionResult<T>
        {
            IsSuccess = false,
            Message = message
        };
    }
}