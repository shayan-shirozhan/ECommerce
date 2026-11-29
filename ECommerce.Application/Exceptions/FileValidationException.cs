namespace ECommerce.Application.Exceptions;

public sealed class FileValidationException(string message) : Exception(message);
