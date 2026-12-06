using DuoLINQo.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DuoLINQo.Api.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261206004000_PreventDuplicateSessionQuestionAttempts")]
    public partial class PreventDuplicateSessionQuestionAttempts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PracticeAttempts_SessionId",
                table: "PracticeAttempts");

            migrationBuilder.CreateIndex(
                name: "IX_PracticeAttempts_SessionId_QuestionId",
                table: "PracticeAttempts",
                columns: new[] { "SessionId", "QuestionId" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PracticeAttempts_SessionId_QuestionId",
                table: "PracticeAttempts");

            migrationBuilder.CreateIndex(
                name: "IX_PracticeAttempts_SessionId",
                table: "PracticeAttempts",
                column: "SessionId");
        }
    }
}
