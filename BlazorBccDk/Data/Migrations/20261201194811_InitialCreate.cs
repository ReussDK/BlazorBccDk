using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorBccDk.Data.Migrations;

/// <inheritdoc />
public partial class _20261201194811_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Posts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Image = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Excerpt = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsPublished = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Posts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Posts_Category",
            table: "Posts",
            column: "Category");

        migrationBuilder.CreateIndex(
            name: "IX_Posts_IsPublished_Date",
            table: "Posts",
            columns: new[] { "IsPublished", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_Posts_Slug",
            table: "Posts",
            column: "Slug",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Posts");
    }
}
