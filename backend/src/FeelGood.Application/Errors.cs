namespace FeelGood.Application;

/// <summary>An expected problem whose message may be shown to the user.</summary>
public abstract class UserException(string message) : Exception(message);

/// <summary>A business rule does not allow the action.</summary>
public sealed class BusinessException(string message) : UserException(message);

public sealed class NotFoundException(string message) : UserException(message);

public sealed class InvalidInputException(string message) : UserException(message);

public sealed class FileTooLargeException(string message) : UserException(message);

public sealed class ServiceUnavailableException(string message) : UserException(message);

public sealed class TooManyAttemptsException(string message, TimeSpan wait) : UserException(message)
{
    public TimeSpan Wait => wait;
}
