namespace Oushodh;

/// <summary>403 <c>plan_required</c> or <c>plan_expired</c>.</summary>
public sealed class PermissionDeniedException(string message, int status, string? code)
    : OushodhException(message, status, code);
