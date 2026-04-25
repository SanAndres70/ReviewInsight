using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReviewInsight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductAnalysisPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cached_product_analyses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NormalizedUrl = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    CacheKeyVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ProductName = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ProductUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    ReportJson = table.Column<string>(type: "text", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cached_product_analyses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "product_analysis_history",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    NormalizedUrl = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    ProductName = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ProductUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: false),
                    SummarySource = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SentimentScore = table.Column<double>(type: "double precision", nullable: false),
                    TotalReviews = table.Column<int>(type: "integer", nullable: false),
                    ProcessedReviewsCount = table.Column<int>(type: "integer", nullable: false),
                    PositiveCount = table.Column<int>(type: "integer", nullable: false),
                    NegativeCount = table.Column<int>(type: "integer", nullable: false),
                    UncertainCount = table.Column<int>(type: "integer", nullable: false),
                    AvailableStoresCount = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_analysis_history", x => x.Id);
                    table.ForeignKey(
                        name: "FK_product_analysis_history_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cached_product_analyses_NormalizedUrl_CacheKeyVersion",
                table: "cached_product_analyses",
                columns: new[] { "NormalizedUrl", "CacheKeyVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_analysis_history_UserId_CreatedAtUtc",
                table: "product_analysis_history",
                columns: new[] { "UserId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cached_product_analyses");

            migrationBuilder.DropTable(
                name: "product_analysis_history");
        }
    }
}
