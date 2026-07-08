using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReviewInsight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalysisReviewDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "product_analysis_history",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAtUtc",
                table: "cached_product_analyses",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "cached_product_analyses",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "analysis_aspects",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AnalysisId = table.Column<Guid>(type: "uuid", nullable: false),
                    AspectText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    AspectType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    MentionCount = table.Column<int>(type: "integer", nullable: false),
                    PositiveMentions = table.Column<int>(type: "integer", nullable: false),
                    NegativeMentions = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_analysis_aspects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_analysis_aspects_product_analysis_history_AnalysisId",
                        column: x => x.AnalysisId,
                        principalTable: "product_analysis_history",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "processed_reviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AnalysisId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    Sentiment = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SentimentScore = table.Column<double>(type: "double precision", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_processed_reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_processed_reviews_product_analysis_history_AnalysisId",
                        column: x => x.AnalysisId,
                        principalTable: "product_analysis_history",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_product_analysis_history_ProductUrl",
                table: "product_analysis_history",
                column: "ProductUrl");

            migrationBuilder.CreateIndex(
                name: "IX_cached_product_analyses_ExpiresAtUtc",
                table: "cached_product_analyses",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_cached_product_analyses_ProductUrl",
                table: "cached_product_analyses",
                column: "ProductUrl");

            migrationBuilder.CreateIndex(
                name: "IX_analysis_aspects_AnalysisId_AspectText_AspectType",
                table: "analysis_aspects",
                columns: new[] { "AnalysisId", "AspectText", "AspectType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_processed_reviews_AnalysisId_SortOrder",
                table: "processed_reviews",
                columns: new[] { "AnalysisId", "SortOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analysis_aspects");

            migrationBuilder.DropTable(
                name: "processed_reviews");

            migrationBuilder.DropIndex(
                name: "IX_product_analysis_history_ProductUrl",
                table: "product_analysis_history");

            migrationBuilder.DropIndex(
                name: "IX_cached_product_analyses_ExpiresAtUtc",
                table: "cached_product_analyses");

            migrationBuilder.DropIndex(
                name: "IX_cached_product_analyses_ProductUrl",
                table: "cached_product_analyses");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "product_analysis_history");

            migrationBuilder.DropColumn(
                name: "ExpiresAtUtc",
                table: "cached_product_analyses");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "cached_product_analyses");
        }
    }
}
