using BlazorBccDk.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorBccDk.Data;

public sealed class BlogDbContext(DbContextOptions<BlogDbContext> options) : DbContext(options)
{
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Post>(e =>
        {
            e.HasIndex(p => p.Slug).IsUnique();
            e.HasIndex(p => new { p.IsPublished, p.Date });
            e.HasIndex(p => p.WordPressId).IsUnique().HasFilter("[WordPressId] IS NOT NULL");
            e.Ignore(p => p.Url);
            e.HasMany(p => p.Categories)
             .WithMany(c => c.Posts)
             .UsingEntity("PostCategories",
                 r => r.HasOne(typeof(Category)).WithMany().HasForeignKey("CategoryId").OnDelete(DeleteBehavior.Cascade),
                 l => l.HasOne(typeof(Post)).WithMany().HasForeignKey("PostId").OnDelete(DeleteBehavior.Cascade),
                 j => j.HasKey("PostId", "CategoryId"));
        });

        b.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
            e.HasIndex(c => c.Slug).IsUnique();
            e.HasIndex(c => c.WordPressId).IsUnique().HasFilter("[WordPressId] IS NOT NULL");
        });
    }

    /// <summary>
    /// Applies migrations, then gives categories carried over by the CategoriesAndWordPressIds
    /// migration (temporary "tmp-" slugs) proper URL slugs.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<BlogDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        await db.Database.MigrateAsync();

        var temporary = await db.Categories.Where(c => c.Slug.StartsWith("tmp-")).ToListAsync();
        if (temporary.Count == 0) return;

        var taken = (await db.Categories.Where(c => !c.Slug.StartsWith("tmp-")).Select(c => c.Slug).ToListAsync()).ToHashSet();
        foreach (var category in temporary)
        {
            var baseSlug = BlogService.Slugify(category.Name);
            if (baseSlug.Length == 0) baseSlug = "kategori";
            var slug = baseSlug;
            for (var i = 2; !taken.Add(slug); i++) slug = $"{baseSlug}-{i}";
            category.Slug = slug;
        }
        await db.SaveChangesAsync();
    }
}
