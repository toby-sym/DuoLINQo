using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DuoLINQo.Api.Migrations;

public partial class SaveInFlightCodeDrafts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CodeDraft",
            table: "SessionQuestions",
            type: "character varying(20000)",
            maxLength: 20000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CodeDraft",
            table: "SessionQuestions");
    }
}
