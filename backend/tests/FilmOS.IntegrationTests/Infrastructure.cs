using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using FilmOS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FilmOS.IntegrationTests;

/// <summary>One PostgreSQL container per test run; real transactions and constraints (spec §28).</summary>
public sealed class FilmOsFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("filmos_test")
        .Build();

    public async Task InitializeAsync() => await _pg.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _pg.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:FilmOS", _pg.GetConnectionString());
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("Outbox:Enabled", "false"); // tests assert on pending outbox rows
    }

    public FilmOsDbContext CreateDb() => Services.CreateScope().ServiceProvider.GetRequiredService<FilmOsDbContext>();
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<FilmOsFactory>;

public sealed class Api(HttpClient http, Guid userId)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    public Guid UserId { get; } = userId;
    public HttpClient Http { get; } = http;

    public static async Task<Api> NewUserAsync(FilmOsFactory f, string name)
    {
        var http = f.CreateClient();
        var res = await http.PostAsJsonAsync("/api/dev/users", new { displayName = name, email = $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}@example.test" });
        res.EnsureSuccessStatusCode();
        var id = (await res.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<Guid>();
        http.DefaultRequestHeaders.Add("X-FilmOS-User", id.ToString());
        return new Api(http, id);
    }

    public async Task<JsonNode> Post(string url, object body, HttpStatusCode? expect = null) => await Send(HttpMethod.Post, url, body, expect);
    public async Task<JsonNode> Patch(string url, object body, HttpStatusCode? expect = null) => await Send(HttpMethod.Patch, url, body, expect);
    public async Task<JsonNode> Put(string url, object body, HttpStatusCode? expect = null) => await Send(HttpMethod.Put, url, body, expect);
    public async Task<JsonNode> Get(string url, HttpStatusCode? expect = null) => await Send(HttpMethod.Get, url, null, expect);

    public async Task<HttpStatusCode> Status(HttpMethod method, string url, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body, options: Json);
        return (await Http.SendAsync(req)).StatusCode;
    }

    public async Task<JsonNode> Send(HttpMethod method, string url, object? body, HttpStatusCode? expect, IDictionary<string, string>? headers = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body, options: Json);
        if (headers is not null) foreach (var (k, v) in headers) req.Headers.Add(k, v);
        var res = await Http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        if (expect is { } e)
            Assert.True(res.StatusCode == e, $"{method} {url}: expected {(int)e} but got {(int)res.StatusCode}: {text}");
        else
            Assert.True(res.IsSuccessStatusCode, $"{method} {url}: {(int)res.StatusCode} {text}");
        return string.IsNullOrWhiteSpace(text) ? new JsonObject() : JsonNode.Parse(text)!;
    }

    public async Task<JsonNode> ImportFountain(Guid projectId, string fileName, string content, string? manifest = null, HttpStatusCode? expect = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(content)), "file", fileName);
        if (manifest is not null) form.Add(new StringContent(manifest), "manifest");
        var res = await Http.PostAsync($"/api/projects/{projectId}/screenplay-imports", form);
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(expect is null ? res.IsSuccessStatusCode : res.StatusCode == expect, $"import: {(int)res.StatusCode} {text}");
        return JsonNode.Parse(text)!;
    }

    public async Task<Guid> NewProject(string title = "Test Film")
    {
        var p = await Post("/api/projects", new { title }, HttpStatusCode.Created);
        return p["id"]!.GetValue<Guid>();
    }
}

public static class JsonExt
{
    public static Guid Id(this JsonNode n) => n["id"]!.GetValue<Guid>();
    public static Guid G(this JsonNode n, string key) => n[key]!.GetValue<Guid>();
    public static string S(this JsonNode n, string key) => n[key]!.GetValue<string>();
    public static long L(this JsonNode n, string key) => n[key]!.GetValue<long>();
    public static JsonArray A(this JsonNode n, string? key = null) => (key is null ? n : n[key]!).AsArray();
    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "fountain", name));
}
