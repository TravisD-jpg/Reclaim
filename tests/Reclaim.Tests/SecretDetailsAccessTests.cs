using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Reclaim.Api;
using Reclaim.Api.Data;

namespace Reclaim.Tests;

// Starts the real API against Neon and checks that hidden details never reach a regular user.
// Only reads data. Skipped (passes with no checks) when DATABASE_URL isn't set.
public class SecretDetailsAccessTests
{
    private const string Student = "jk214@uakron.edu";
    private const string Staff = "ml57@uakron.edu";
    private const string Password = "reclaim";

    private record ItemWithDetail(int ItemId, string DetailText);

    [Fact]
    public async Task RegularUsersNeverSeeSecretDetails()
    {
        var item = await FindItemWithDetail();
        if (item == null)
        {
            return;
        }
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        await LogIn(client, Student);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/items/{item.ItemId}/secret-details")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/items/{item.ItemId}/verification?userId=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/verification-attempts")).StatusCode);

        string[] publicPages = [$"/api/items/{item.ItemId}", $"/api/items/{item.ItemId}/history", "/api/items?status=stored"];
        foreach (var page in publicPages)
        {
            var body = await client.GetStringAsync(page);
            Assert.DoesNotContain(item.DetailText, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task SignedOutVisitorsAreTurnedAway()
    {
        var item = await FindItemWithDetail();
        if (item == null)
        {
            return;
        }
        await using var factory = new WebApplicationFactory<Program>();

        var response = await factory.CreateClient().GetAsync($"/api/items/{item.ItemId}/secret-details");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StaffCanReadSecretDetails()
    {
        var item = await FindItemWithDetail();
        if (item == null)
        {
            return;
        }
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        await LogIn(client, Staff);

        var body = await client.GetStringAsync($"/api/items/{item.ItemId}/secret-details");

        Assert.Contains(item.DetailText, body);
    }

    private static async Task LogIn(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
    }

    private static async Task<ItemWithDetail?> FindItemWithDetail()
    {
        EnvFile.Load();
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (databaseUrl == null)
        {
            return null;
        }
        await using var connection = new NpgsqlConnection(DatabaseUrl.ToConnectionString(databaseUrl));
        return await connection.QueryFirstAsync<ItemWithDetail>(
            """
            SELECT d.item_id, d.detail_text
            FROM itemsecretdetails d JOIN items i ON i.item_id = d.item_id
            WHERE i.status = 'stored'
            ORDER BY d.item_id
            LIMIT 1
            """);
    }
}
