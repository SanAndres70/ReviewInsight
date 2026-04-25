using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReviewInsight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHistoryNormalizedUrlIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_product_analysis_history_UserId_NormalizedUrl_CreatedAtUtc",
                table: "product_analysis_history",
                columns: new[] { "UserId", "NormalizedUrl", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_product_analysis_history_UserId_NormalizedUrl_CreatedAtUtc",
                table: "product_analysis_history");
        }
    }
}
