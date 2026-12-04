using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorBccDk.Data.Migrations;

/// <summary>
/// Single category string -> many-to-many Categories, plus WordPress ids for re-runnable imports.
/// Existing category values are carried over (with temporary "tmp-" slugs that
/// BlogDbContext.InitializeAsync replaces with proper slugs), and the 8 old sample posts are removed.
/// </summary>
public partial class _20261201201825_CategoriesAndWordPressIds : Migration
{
    private static readonly string[] SampleSlugs =
    [
        "trivsel-pa-tur-for-flere-generationer",
        "laes-vores-aarsrapport-for-2025",
        "en-dejlig-midsommeraften",
        "til-minde-om-jesus",
        "aktivitetsdag-for-alle-generationer",
        "bible-kids-day",
        "17-maj-fejring",
        "vintertur-til-fjeldet",
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // 1. New tables and columns
        migrationBuilder.AddColumn<int>(
            name: "WordPressId",
            table: "Posts",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                WordPressId = table.Column<int>(type: "int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PostCategories",
            columns: table => new
            {
                PostId = table.Column<int>(type: "int", nullable: false),
                CategoryId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PostCategories", x => new { x.PostId, x.CategoryId });
                table.ForeignKey(
                    name: "FK_PostCategories_Categories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "Categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PostCategories_Posts_PostId",
                    column: x => x.PostId,
                    principalTable: "Posts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // 2. Carry existing single-category values over (temporary slugs, fixed at startup)
        migrationBuilder.Sql("""
            INSERT INTO [Categories] ([Name], [Slug])
            SELECT d.[Category], CONCAT('tmp-', ROW_NUMBER() OVER (ORDER BY d.[Category]))
            FROM (SELECT DISTINCT LTRIM(RTRIM([Category])) AS [Category] FROM [Posts] WHERE LTRIM(RTRIM([Category])) <> '') d;

            INSERT INTO [PostCategories] ([PostId], [CategoryId])
            SELECT p.[Id], c.[Id]
            FROM [Posts] p
            JOIN [Categories] c ON c.[Name] = LTRIM(RTRIM(p.[Category]));
            """);

        // 3. Remove the old sample posts (never touches imported posts)
        var slugList = string.Join(", ", SampleSlugs.Select(s => $"N'{s}'"));
        migrationBuilder.Sql($"""
            DELETE FROM [Posts] WHERE [WordPressId] IS NULL AND [Slug] IN ({slugList});
            DELETE FROM [Categories] WHERE NOT EXISTS (SELECT 1 FROM [PostCategories] pc WHERE pc.[CategoryId] = [Categories].[Id]);
            """);

        // 4. Drop the old column
        migrationBuilder.DropIndex(
            name: "IX_Posts_Category",
            table: "Posts");

        migrationBuilder.DropColumn(
            name: "Category",
            table: "Posts");

        // Indexes
        migrationBuilder.CreateIndex(
            name: "IX_Posts_WordPressId",
            table: "Posts",
            column: "WordPressId",
            unique: true,
            filter: "[WordPressId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Name",
            table: "Categories",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Slug",
            table: "Categories",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Categories_WordPressId",
            table: "Categories",
            column: "WordPressId",
            unique: true,
            filter: "[WordPressId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PostCategories_CategoryId",
            table: "PostCategories",
            column: "CategoryId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Restore the single column from each post's alphabetically first category.
        migrationBuilder.AddColumn<string>(
            name: "Category",
            table: "Posts",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("""
            UPDATE p SET [Category] = ISNULL(
                (SELECT TOP 1 c.[Name] FROM [PostCategories] pc JOIN [Categories] c ON c.[Id] = pc.[CategoryId]
                 WHERE pc.[PostId] = p.[Id] ORDER BY c.[Name]), N'Aktuelt')
            FROM [Posts] p;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Posts_Category",
            table: "Posts",
            column: "Category");

        migrationBuilder.DropTable(
            name: "PostCategories");

        migrationBuilder.DropTable(
            name: "Categories");

        migrationBuilder.DropIndex(
            name: "IX_Posts_WordPressId",
            table: "Posts");

        migrationBuilder.DropColumn(
            name: "WordPressId",
            table: "Posts");
    }
}
