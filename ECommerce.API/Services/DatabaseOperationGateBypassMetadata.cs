namespace ECommerce.API.Services;

/// <summary>
/// Marks endpoints that must remain callable without taking a shared database-operation lease.
/// Only the reset endpoint may acquire the exclusive lease; liveness does not access the database.
/// </summary>
public sealed class DatabaseOperationGateBypassMetadata
{
}
