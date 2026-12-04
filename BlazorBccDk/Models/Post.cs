using System.ComponentModel.DataAnnotations;

namespace BlazorBccDk.Models;

public sealed class Post
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Slug skal udfyldes"), StringLength(200)]
    [RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$", ErrorMessage = "Slug må kun indeholde små bogstaver a-z, tal og bindestreger")]
    public string Slug { get; set; } = "";

    [Required(ErrorMessage = "Titel skal udfyldes"), StringLength(300)]
    public string Title { get; set; } = "";

    public DateTime Date { get; set; } = DateTime.Now;

    public List<Category> Categories { get; set; } = [];

    /// <summary>Id of the post on the WordPress site it was imported from (null = written here).</summary>
    public int? WordPressId { get; set; }

    [StringLength(500)]
    public string? Image { get; set; }

    [StringLength(1000)]
    public string Excerpt { get; set; } = "";

    /// <summary>Post body as HTML.</summary>
    public string Content { get; set; } = "";

    public bool IsPublished { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Computed (not stored)
    public string Url => $"/{Date:yyyy}/{Date:MM}/{Slug}";
}

public sealed class Category
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, StringLength(100)]
    public string Slug { get; set; } = "";

    /// <summary>Id of the category on the WordPress site it was imported from.</summary>
    public int? WordPressId { get; set; }

    public List<Post> Posts { get; set; } = [];
}

public sealed class SiteSettings
{
    public string Name { get; set; } = "BCC Blog";
    public string Description { get; set; } = "";
    public string? LogoUrl { get; set; }
    public string? LogoUrlDark { get; set; }
    public string HeroTitle { get; set; } = "";
    public string HeroText { get; set; } = "";
    public string HeroImage { get; set; } = "";
}

public sealed class AdminSettings
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}
