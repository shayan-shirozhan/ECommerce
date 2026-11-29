using ECommerce.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ECommerce.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ECommerceDbContext))]
[Migration("20261129170000_BackfillExistingEmailConfirmation")]
public sealed class BackfillExistingEmailConfirmation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Preserve access for accounts that existed before mandatory email confirmation was introduced.
        // The migration runs once; users registered after deployment remain unconfirmed until they verify.
        migrationBuilder.Sql("UPDATE \"AspNetUsers\" SET \"EmailConfirmed\" = TRUE WHERE \"EmailConfirmed\" = FALSE;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Intentionally do not un-confirm users: some may have completed a real confirmation
        // after this migration was applied, and rolling back must not revoke that verification.
    }
}
