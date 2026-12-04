using System.Net;
using System.Text.Json;

namespace Athena.IntegrationTests;

public class DiscoverApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static object Body(
        string title,
        string visibility = "public",
        string discipline = "photography",
        int? year = 2024,
        string? medium = null,
        string? license = null,
        string? dimensions = null,
        DateTimeOffset? publishAt = null) => new
        {
            title,
            discipline,
            year,
            medium,
            visibility,
            publishAt,
            license,
            dimensions,
        };

    private static async Task<Guid> CreateWork(TestClient client, object body)
    {
        var response = await client.PostAsync("/api/me/works", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("work").GetProperty("id").GetGuid();
    }

    private async Task<string[]> Titles(string query)
    {
        var page = await Json(await fixture.NewClient().GetAsync($"/api/works{query}"));
        return page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!).ToArray();
    }

    [DatabaseFact]
    public async Task Discover_lists_only_public_works_of_all_artists_newest_first()
    {
        var (a, _) = await fixture.CreateLoggedInUserAsync();
        var (b, userB) = await fixture.CreateLoggedInUserAsync();
        await CreateWork(a, Body("A first"));
        fixture.Time.Advance(TimeSpan.FromSeconds(5));
        await CreateWork(b, Body("B second"));
        fixture.Time.Advance(TimeSpan.FromSeconds(5));
        await CreateWork(a, Body("Hidden draft", visibility: "draft"));
        await CreateWork(a, Body("Hidden private", visibility: "private"));
        await CreateWork(b, Body("A third"));

        var titles = await Titles("");

        Assert.Equal(["A third", "B second", "A first"], titles.Where(t => !t.StartsWith("Hidden") && (t.StartsWith('A') || t.StartsWith('B'))));
        Assert.DoesNotContain("Hidden draft", titles);
        Assert.DoesNotContain("Hidden private", titles);

        var page = await Json(await fixture.NewClient().GetAsync("/api/works?q=B%20second"));
        var item = page.GetProperty("items")[0];
        Assert.Equal(userB.Username, item.GetProperty("author").GetProperty("username").GetString());
        Assert.Equal("photography", item.GetProperty("discipline").GetProperty("slug").GetString());
    }

    [DatabaseFact]
    public async Task Discover_includes_scheduled_drafts_once_published_and_excludes_deleted_works()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        await CreateWork(client, Body("Scheduled one", visibility: "draft", publishAt: fixture.Time.GetUtcNow().AddMinutes(5)));
        var doomed = await CreateWork(client, Body("Doomed one"));

        Assert.DoesNotContain("Scheduled one", await Titles(""));
        Assert.Contains("Doomed one", await Titles(""));

        fixture.Time.Advance(TimeSpan.FromMinutes(6));
        await client.DeleteAsync($"/api/me/works/{doomed}");

        var titles = await Titles("");
        Assert.Contains("Scheduled one", titles);
        Assert.DoesNotContain("Doomed one", titles);
    }

    [DatabaseFact]
    public async Task Discover_filters_by_discipline_year_and_text()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        await CreateWork(client, Body("Filter photo 2023", discipline: "photography", year: 2023, medium: "35 mm film"));
        await CreateWork(client, Body("Filter paint 2024", discipline: "traditional-art", year: 2024, medium: "Oil on linen"));
        await CreateWork(client, Body("Filter 100% done", discipline: "digital-art", year: 2024));

        Assert.Equal(["Filter paint 2024"], await Titles("?discipline=traditional-art&q=filter"));
        Assert.Equal(["Filter photo 2023"], await Titles("?year=2023&q=filter"));
        Assert.Equal(["Filter paint 2024"], await Titles("?q=OIL%20ON"));            // Medium, ohne Gross-/Kleinschreibung
        Assert.Equal(["Filter 100% done"], await Titles("?q=100%25"));               // % ist kein Platzhalter
        Assert.Empty(await Titles("?q=_______________"));                              // _ ist kein Platzhalter
        Assert.Empty(await Titles("?discipline=writing&q=filter"));
    }

    [DatabaseFact]
    public async Task Discover_sorts_and_pages()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        foreach (var n in Enumerable.Range(1, 5))
        {
            await CreateWork(client, Body($"Paged {n}"));
            fixture.Time.Advance(TimeSpan.FromSeconds(2));
        }

        Assert.Equal(["Paged 5", "Paged 4"], await Titles("?q=paged&limit=2"));
        Assert.Equal(["Paged 1", "Paged 2"], await Titles("?q=paged&limit=2&sort=oldest"));
        Assert.Equal(["Paged 3", "Paged 2"], await Titles("?q=paged&limit=2&offset=2"));

        var first = await Json(await fixture.NewClient().GetAsync("/api/works?q=paged&limit=2"));
        var last = await Json(await fixture.NewClient().GetAsync("/api/works?q=paged&limit=2&offset=4"));
        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.False(last.GetProperty("hasMore").GetBoolean());
        Assert.Single(last.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task Discover_needs_no_login_and_ignores_nonsense_paging_values()
    {
        var response = await fixture.NewClient().GetAsync("/api/works?limit=-5&offset=-3&sort=whatever");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [DatabaseFact]
    public async Task A_work_has_a_license_and_dimensions()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var defaults = await Json(await client.PostAsync("/api/me/works", Body("Default license")));
        var set = await Json(await client.PostAsync("/api/me/works", Body("Set license", license: "cc-by-nc", dimensions: "80 × 60 cm")));

        Assert.Equal("all-rights-reserved", defaults.GetProperty("work").GetProperty("license").GetString());
        Assert.Equal("cc-by-nc", set.GetProperty("work").GetProperty("license").GetString());
        Assert.Equal("80 × 60 cm", set.GetProperty("work").GetProperty("dimensions").GetString());
    }

    [DatabaseFact]
    public async Task An_unknown_license_is_rejected_at_the_field()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PostAsync("/api/me/works", Body("Bad license", license: "do-what-you-want"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("license", out _));
    }
}
