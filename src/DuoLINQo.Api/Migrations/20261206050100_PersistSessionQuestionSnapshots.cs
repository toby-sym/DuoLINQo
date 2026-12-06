using DuoLINQo.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DuoLINQo.Api.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261206050100_PersistSessionQuestionSnapshots")]
    public partial class PersistSessionQuestionSnapshots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "QuestionSnapshotJson",
                table: "SessionQuestions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuestionSnapshotJson",
                table: "PracticeAttempts",
                type: "jsonb",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuestionSnapshotJson",
                table: "PracticeAttempts");

            migrationBuilder.DropColumn(
                name: "QuestionSnapshotJson",
                table: "SessionQuestions");
        }
    }
}
