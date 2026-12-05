using DuoLINQo.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DuoLINQo.Api.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261205065000_EnforceSingleActivePracticeSession")]
public partial class EnforceSingleActivePracticeSession : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_PracticeSessions_UserId_Active",
            table: "PracticeSessions",
            column: "UserId",
            unique: true,
            filter: "\"CompletedAt\" IS NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_PracticeSessions_UserId_Active",
            table: "PracticeSessions");
    }
}
