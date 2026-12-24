using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using api_dotnet.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace api_dotnet.Tests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public const string ConnectionEnvironmentVariable =
        "CAREFLOW_TEST_POSTGRES_CONNECTION";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable)))
        {
            Skip =
                $"{ConnectionEnvironmentVariable} is not set; " +
                "the PostgreSQL provider contract runs in CI.";
        }
    }
}

public sealed class PostgresApiWorkflowIntegrationTests
{
    [PostgresFact]
    [Trait("Database", "PostgreSQL")]
    public async Task OwnerPetAndRecordWorkflow_PersistsThroughRealPostgreSqlProvider()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            PostgresFactAttribute.ConnectionEnvironmentVariable)!;

        await using var factory = new PostgresCareFlowApiFactory(connectionString);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var suffix = Guid.NewGuid().ToString("N");
        var ownerResponse = await client.PostAsJsonAsync("/api/owners", new
        {
            name = $"PostgreSQL Owner {suffix}",
            phone = "555-0188",
            email = $"postgres-{suffix}@example.com",
            ownerAddress = new
            {
                country = "CA",
                province = "ON",
                city = "Toronto",
                street = "1 Provider Contract Way",
                postalCode = "M5V 1A1"
            }
        });

        Assert.Equal(HttpStatusCode.Created, ownerResponse.StatusCode);
        var ownerId = await ReadIdAsync(ownerResponse);

        var petResponse = await client.PostAsJsonAsync("/api/pets", new
        {
            ownerId,
            name = $"Postgres Pet {suffix}",
            species = "Canine",
            breed = "Mixed",
            birthDate = "2022-04-03"
        });

        Assert.Equal(HttpStatusCode.Created, petResponse.StatusCode);
        var petId = await ReadIdAsync(petResponse);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CareflowDb>();
            Assert.Equal(
                "Npgsql.EntityFrameworkCore.PostgreSQL",
                db.Database.ProviderName);
            Assert.True(await db.Owners.AsNoTracking().AnyAsync(owner => owner.Id == ownerId));
            Assert.True(await db.Pets.AsNoTracking().AnyAsync(pet => pet.Id == petId));
        }

        var blockedOwnerDelete = await client.DeleteAsync($"/api/owners/{ownerId}");
        Assert.Equal(HttpStatusCode.BadRequest, blockedOwnerDelete.StatusCode);

        // A local offset on purpose: Npgsql rejects anything but UTC for timestamptz.
        var noteResponse = await client.PostAsJsonAsync("/api/clinicalnotes", new
        {
            petId,
            recordedAt = "2026-03-02T09:30:00-05:00",
            content = "Weight stable."
        });
        Assert.Equal(HttpStatusCode.Created, noteResponse.StatusCode);
        var noteId = await ReadIdAsync(noteResponse);

        var reportResponse = await client.PostAsJsonAsync("/api/labreports", new
        {
            petId,
            testType = "CBC",
            collectedAt = "2026-03-02T08:00:00-05:00"
        });
        Assert.Equal(HttpStatusCode.Created, reportResponse.StatusCode);
        var reportId = await ReadIdAsync(reportResponse);

        var resultResponse = await client.PostAsJsonAsync("/api/labresults", new
        {
            labReportId = reportId,
            analyteName = "White blood cells",
            valueNumeric = 19.2,
            refLow = 6.0,
            refHigh = 17.0
        });
        Assert.Equal(HttpStatusCode.Created, resultResponse.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/owners/{ownerId}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.DeleteAsync($"/api/pets/{petId}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/labreports/{reportId}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/clinicalnotes/{noteId}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/pets/{petId}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/owners/{ownerId}")).StatusCode);
    }

    private static async Task<int> ReadIdAsync(HttpResponseMessage response)
    {
        await using var body = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(body);
        return json.RootElement.GetProperty("id").GetInt32();
    }

    private sealed class PostgresCareFlowApiFactory(string connectionString)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString
                });
            });
        }
    }
}
