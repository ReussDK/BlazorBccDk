namespace BlazorBccDk.Components.Layout;

public sealed record MenuItem(string Title, string Href, IReadOnlyList<MenuItem>? Children = null)
{
    public bool IsExternal => Href.StartsWith("http", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Navigation used by the header and footer (content from bcc.dk). Edit here to change the menus.</summary>
public static class Menu
{
    public static readonly IReadOnlyList<MenuItem> Primary =
    [
        new("Aktuelt", "/aktuelt"),
        new("Om os", "/om-os"),
        new("Vores tro", "/vores-tro"),
        new("Menigheder", "/menigheder"),
        new("Vores historie", "/vores-historie"),
    ];

    public static readonly MenuItem Contact = new("Kontakt os", "/kontakt-os");

    public const string Instagram = "https://www.instagram.com/brunstadchristianchurch/";

    public static readonly IReadOnlyList<MenuItem> Footer =
    [
        new("Om BCC", "#",
        [
            new("Om os", "/om-os"),
            new("Vores tro", "/vores-tro"),
            new("Menigheder", "/menigheder"),
            new("Vores historie", "/vores-historie"),
        ]),
        new("Kontakt", "#",
        [
            new("Kontakt os", "/kontakt-os"),
            new("Cookiepolitik", "/cookiepolitik-eu"),
            new("Instagram", Instagram),
        ]),
        new("Links", "#",
        [
            new("AktivKristendom", "https://aktivkristendom.dk/"),
            new("BCC internationalt", "https://bcc.no/en/"),
        ]),
    ];
}
