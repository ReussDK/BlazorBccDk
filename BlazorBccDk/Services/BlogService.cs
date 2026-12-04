using System.Globalization;
using System.Text;
using BlazorBccDk.Data;
using BlazorBccDk.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorBccDk;

/// <summary>Category with the number of published posts in it.</summary>
public sealed record CategoryCount(string Name, string Slug, int Count);

/// <summary>
/// Read/write access to blog posts. Public methods only return published posts;
/// the "Admin" methods see everything.
/// Uses a DbContext factory so it works both in static pages and interactive (admin) circuits.
/// </summary>
public sealed class BlogService(IDbContextFactory<BlogDbContext> dbFactory)
{
    private static readonly CultureInfo Danish = CultureInfo.GetCultureInfo("da-DK");

    // ---------- Public site ----------

    public async Task<List<Post>> LatestAsync(int count)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await Published(db).Take(count).ToListAsync();
    }

    /// <summary>One page of published posts (optionally in a category) plus the total count.</summary>
    public async Task<(List<Post> Posts, int Total)> PageAsync(string? categorySlug, int page, int pageSize)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = Published(db);
        if (categorySlug is not null)
            query = query.Where(p => p.Categories.Any(c => c.Slug == categorySlug));

        var total = await query.CountAsync();
        var posts = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return (posts, total);
    }

    public async Task<Category?> FindCategoryAsync(string slug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == slug);
    }

    /// <summary>A published post at /{year}/{month}/{slug}; null when missing, a draft, or the date doesn't match.</summary>
    public async Task<Post?> FindAsync(int year, int month, string slug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var post = await db.Posts.AsNoTracking()
            .Include(p => p.Categories.OrderBy(c => c.Name))
            .FirstOrDefaultAsync(p => p.IsPublished && p.Slug == slug);
        return post is not null && post.Date.Year == year && post.Date.Month == month ? post : null;
    }

    /// <summary>Categories that have published posts, alphabetically, with counts of published posts.</summary>
    public async Task<List<CategoryCount>> CategoriesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var rows = await db.Categories
            .Select(c => new { c.Name, c.Slug, Count = c.Posts.Count(p => p.IsPublished) })
            .Where(c => c.Count > 0)
            .OrderBy(c => c.Name)
            .ToListAsync();
        return rows.Select(r => new CategoryCount(r.Name, r.Slug, r.Count)).ToList();
    }

    public async Task<List<Post>> SearchAsync(string query, int max = 8)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var q = query.Trim();
        await using var db = await dbFactory.CreateDbContextAsync();
        return await Published(db)
            .Where(p => p.Title.Contains(q) || p.Excerpt.Contains(q) || p.Content.Contains(q))
            .Take(max)
            .ToListAsync();
    }

    // ---------- Admin ----------

    public async Task<List<Post>> AdminListAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Posts.AsNoTracking()
            .Include(p => p.Categories.OrderBy(c => c.Name))
            .OrderByDescending(p => p.Date)
            .ToListAsync();
    }

    public async Task<Post?> GetAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Posts.AsNoTracking().Include(p => p.Categories).FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<List<Category>> AllCategoriesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
    }

    /// <summary>Returns the category with this name (ignoring case), creating it if needed.</summary>
    public async Task<Category> GetOrCreateCategoryAsync(string name)
    {
        name = name.Trim();
        await using var db = await dbFactory.CreateDbContextAsync();
        var existing = await db.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == name.ToLower());
        if (existing is not null) return existing;

        var baseSlug = Slugify(name);
        if (baseSlug.Length == 0) baseSlug = "kategori";
        var slug = baseSlug;
        for (var i = 2; await db.Categories.AnyAsync(c => c.Slug == slug); i++) slug = $"{baseSlug}-{i}";

        var category = new Category { Name = name, Slug = slug };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category;
    }

    public async Task<bool> SlugExistsAsync(string slug, int exceptId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Posts.AnyAsync(p => p.Slug == slug && p.Id != exceptId);
    }

    /// <summary>Inserts (Id == 0) or updates a post and sets its categories to exactly <paramref name="categoryIds"/>.</summary>
    public async Task SaveAsync(Post post, IReadOnlyCollection<int> categoryIds)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var entity = post.Id == 0
            ? new Post { CreatedAt = DateTime.UtcNow }
            : await db.Posts.Include(p => p.Categories).FirstAsync(p => p.Id == post.Id);

        entity.Slug = post.Slug;
        entity.Title = post.Title;
        entity.Date = post.Date;
        entity.Image = string.IsNullOrWhiteSpace(post.Image) ? null : post.Image.Trim();
        entity.Excerpt = post.Excerpt;
        entity.Content = ArticleHtml.Sanitize(post.Content);
        entity.IsPublished = post.IsPublished;
        entity.UpdatedAt = DateTime.UtcNow;

        var categories = await db.Categories.Where(c => categoryIds.Contains(c.Id)).ToListAsync();
        entity.Categories.Clear();
        entity.Categories.AddRange(categories);

        if (post.Id == 0) db.Posts.Add(entity);
        await db.SaveChangesAsync();
        post.Id = entity.Id;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var post = await db.Posts.Include(p => p.Categories).FirstOrDefaultAsync(p => p.Id == id);
        if (post is null) return;
        db.Posts.Remove(post);
        await db.SaveChangesAsync();
    }

    // ---------- Helpers ----------

    private static IQueryable<Post> Published(BlogDbContext db) =>
        db.Posts.AsNoTracking().Where(p => p.IsPublished).OrderByDescending(p => p.Date);

    /// <summary>Formats like the original site: "tor 2. jul 2026".</summary>
    public static string FormatDate(DateTime d)
    {
        var f = Danish.DateTimeFormat;
        var day = f.GetAbbreviatedDayName(d.DayOfWeek).TrimEnd('.');
        var month = f.GetAbbreviatedMonthName(d.Month).TrimEnd('.');
        return $"{day} {d.Day}. {month} {d.Year}";
    }

    public static string Slugify(string text)
    {
        var s = text.ToLowerInvariant().Replace("æ", "ae").Replace("ø", "o").Replace("å", "a");
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c)) sb.Append(c);
            else if ((c == ' ' || c == '-' || c == '_') && sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        return sb.ToString().Trim('-');
    }
}
