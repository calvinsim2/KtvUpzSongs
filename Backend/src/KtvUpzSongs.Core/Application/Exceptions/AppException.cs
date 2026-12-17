namespace KtvUpzSongs.Core.Application.Exceptions;

public enum AppError
{
    Validation,
    NotFound,
    Conflict
}

public sealed class AppException(AppError error, string message)
    : Exception(message)
{
    public AppError Error { get; } = error;
}
