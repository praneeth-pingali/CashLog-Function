namespace CashLog_Function.Services;

public abstract class ServiceException(string message) : Exception(message);

public sealed class ValidationException(string message) : ServiceException(message);

public sealed class NotFoundException(string message) : ServiceException(message);

public sealed class ConflictException(string message) : ServiceException(message);
