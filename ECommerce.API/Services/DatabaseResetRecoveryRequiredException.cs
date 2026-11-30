namespace ECommerce.API.Services;

public sealed class DatabaseResetRecoveryRequiredException()
    : Exception("A previous Development database reset did not complete. Retry the reset before using the API.");
