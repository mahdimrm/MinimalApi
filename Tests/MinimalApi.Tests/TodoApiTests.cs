using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MinimalTest.Api;
using Persistence;
using Xunit;

namespace MinimalApi.Tests;

public sealed class TodoApiTests : IDisposable
{
    // One open connection keeps the same isolated database alive across HTTP requests.
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;

    public TodoApiTests()
    {
        _connection.Open();
        var host = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        }));

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
        _client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
    }

    [Fact]
    public async Task Changes_are_visible_through_the_list_projection()
    {
        Assert.Empty(await List());
        var id = await Create("Write tests", "Exercise real HTTP routes");
        var item = Assert.Single(await List());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.Equal("Write tests", item.GetProperty("title").GetString());
        Assert.Equal(new[] { "description", "id", "title" }, item.EnumerateObject().Select(p => p.Name).Order());

        var update = await _client.PostAsJsonAsync("/Todo/Update", new { id, title = "Review", description = "Read the diff" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        item = Assert.Single(await List());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.Equal("Review", item.GetProperty("title").GetString());
        Assert.Equal("Read the diff", item.GetProperty("description").GetString());

        var delete = await _client.PostAsJsonAsync("/Todo/Delete", new { id });
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        Assert.Empty(await List());
    }

    [Theory]
    [InlineData(0, 1, "Title")]
    [InlineData(201, 1, "Title")]
    [InlineData(1, 0, "Description")]
    [InlineData(1, 501, "Description")]
    public async Task Invalid_create_returns_field_errors_without_writing(int titleLength, int descriptionLength, string field)
    {
        var response = await _client.PostAsJsonAsync("/Todo/Create", new
        {
            title = new string('t', titleLength),
            description = new string('d', descriptionLength)
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(body.GetProperty("errors").GetProperty(field).EnumerateArray());
        Assert.Empty(await List());
    }

    [Fact]
    public async Task Invalid_update_preserves_the_original_values_at_the_length_limits()
    {
        var title = new string('t', 200);
        var description = new string('d', 500);
        var id = await Create(title, description);
        var response = await _client.PostAsJsonAsync("/Todo/Update", new { id, title = "   ", description = "changed" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var item = Assert.Single(await List());
        Assert.Equal(title, item.GetProperty("title").GetString());
        Assert.Equal(description, item.GetProperty("description").GetString());
    }

    [Theory]
    [InlineData("/Todo/Update")]
    [InlineData("/Todo/Delete")]
    public async Task Missing_item_returns_404_in_both_http_and_json(string route)
    {
        var response = await _client.PostAsJsonAsync(route, new { id = Guid.NewGuid(), title = "Title", description = "Details" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(404, body.GetProperty("statusCode").GetInt32());
    }

    private async Task<Guid> Create(string title, string description)
    {
        var response = await _client.PostAsJsonAsync("/Todo/Create", new { title, description });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("data").GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        return id;
    }

    private async Task<JsonElement[]> List()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/Todo/Get");
        return body.GetProperty("data").GetProperty("todos").EnumerateArray().ToArray();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }
}
