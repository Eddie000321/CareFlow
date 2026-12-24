using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using api_dotnet.Data;
using api_dotnet.Domain;
using api_dotnet.Domain.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace api_dotnet.Tests;

public sealed class ApiWorkflowIntegrationTests
{
    [Fact]
    public async Task OwnerAndPetWorkflow_EnforcesRetentionGuardAcrossHttpPipeline()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var ownerResponse = await client.PostAsJsonAsync("/api/owners", new
        {
            name = "HTTP Test Owner",
            phone = "555-0199",
            email = "http-test@example.com",
            ownerAddress = new
            {
                country = "CA",
                province = "ON",
                city = "Toronto",
                street = "1 Test Street",
                postalCode = "M5V 1A1"
            }
        });

        Assert.Equal(HttpStatusCode.Created, ownerResponse.StatusCode);
        var ownerId = await ReadIdAsync(ownerResponse);

        var petResponse = await client.PostAsJsonAsync("/api/pets", new
        {
            ownerId,
            name = "Milo",
            species = "Canine",
            breed = "Mixed",
            birthDate = "2022-04-03"
        });

        Assert.Equal(HttpStatusCode.Created, petResponse.StatusCode);
        var petId = await ReadIdAsync(petResponse);

        var getPetResponse = await client.GetAsync($"/api/pets/{petId}");
        Assert.Equal(HttpStatusCode.OK, getPetResponse.StatusCode);

        var blockedOwnerDelete = await client.DeleteAsync($"/api/owners/{ownerId}");
        Assert.Equal(HttpStatusCode.BadRequest, blockedOwnerDelete.StatusCode);
        Assert.Contains(
            "Cannot delete an owner with existing pets",
            await blockedOwnerDelete.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        var petDeleteResponse = await client.DeleteAsync($"/api/pets/{petId}");
        Assert.Equal(HttpStatusCode.NoContent, petDeleteResponse.StatusCode);

        var ownerDeleteResponse = await client.DeleteAsync($"/api/owners/{ownerId}");
        Assert.Equal(HttpStatusCode.NoContent, ownerDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task PostPet_ReturnsBadRequest_WhenOwnerDoesNotExist()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var response = await client.PostAsJsonAsync("/api/pets", new
        {
            ownerId = 404,
            name = "Milo",
            species = "Canine",
            birthDate = "2022-04-03"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "Cannot create a pet for an owner that does not exist",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostPet_ReturnsBirthDateValidationError_WhenBirthDateIsMissing()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var response = await client.PostAsJsonAsync("/api/pets", new
        {
            ownerId = 1,
            name = "Milo",
            species = "Canine"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(nameof(PetRequest.BirthDate), problem.Errors.Keys);
    }

    [Fact]
    public async Task PostLabReport_ReturnsFieldValidationErrors_WhenBoundedMetadataIsTooLong()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var response = await client.PostAsJsonAsync("/api/labreports", new
        {
            petId = 1,
            testType = 0,
            labName = new string('L', 129),
            status = new string('S', 33)
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(nameof(LabReport.LabName), problem.Errors.Keys);
        Assert.Contains(nameof(LabReport.Status), problem.Errors.Keys);
    }

    [Fact]
    public async Task PostLabResult_ReturnsFieldValidationErrors_WhenBoundedMetadataIsTooLong()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var response = await client.PostAsJsonAsync("/api/labresults", new
        {
            labReportId = 1,
            analyteCode = "CBC",
            analyteName = "Complete blood count",
            units = new string('U', 33),
            flag = new string('F', 9)
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(nameof(LabResult.Units), problem.Errors.Keys);
        Assert.Contains(nameof(LabResult.Flag), problem.Errors.Keys);
    }

    [Fact]
    public async Task ClinicalRecordWorkflow_CreatesReadsAndUpdatesEveryRecordType()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (_, petId) = await CreateOwnerWithPetAsync(client);

        var noteId = await CreateAsync(client, "/api/clinicalnotes", new
        {
            petId,
            recordedAt = "2026-03-02T09:30:00-05:00",
            author = "Dr. Kim",
            content = "Weight stable."
        });
        await UpdateAsync(client, $"/api/clinicalnotes/{noteId}", new
        {
            petId,
            author = "Dr. Kim",
            content = "Weight stable. Recheck in six months."
        });

        var note = await client.GetFromJsonAsync<ClinicalNoteDto>($"/api/clinicalnotes/{noteId}");
        Assert.NotNull(note);
        Assert.Equal("Milo", note.PetName);
        Assert.Equal("Weight stable. Recheck in six months.", note.Content);
        // Stored as UTC, the only offset PostgreSQL accepts, and kept by the update.
        Assert.Equal(TimeSpan.Zero, note.RecordedAt.Offset);
        Assert.Equal(new DateTimeOffset(2026, 3, 2, 14, 30, 0, TimeSpan.Zero), note.RecordedAt);

        var reportId = await CreateAsync(client, "/api/labreports", new
        {
            petId,
            testType = "CBC",
            labName = "Main Lab",
            status = "Prelim"
        });
        var resultId = await CreateAsync(client, "/api/labresults", new
        {
            labReportId = reportId,
            analyteCode = "WBC",
            analyteName = "White blood cells",
            valueNumeric = 19.2,
            refLow = 6.0,
            refHigh = 17.0
        });
        var result = await client.GetFromJsonAsync<LabResultWithReportDto>($"/api/labresults/{resultId}");
        Assert.NotNull(result);
        Assert.Equal("High", result.Status);
        Assert.Equal("CBC", result.TestType);
        Assert.Equal("Milo", result.PetName);

        await UpdateAsync(client, $"/api/labresults/{resultId}", new
        {
            labReportId = reportId,
            analyteCode = "WBC",
            analyteName = "White blood cells",
            valueNumeric = 12.0,
            refLow = 6.0,
            refHigh = 17.0
        });
        await UpdateAsync(client, $"/api/labreports/{reportId}", new
        {
            petId,
            testType = "CBC",
            labName = "Main Lab",
            status = "Final"
        });

        var report = await client.GetFromJsonAsync<LabReportDto>($"/api/labreports/{reportId}");
        Assert.NotNull(report);
        Assert.Equal("Final", report.Status);
        Assert.Equal(1, report.ResultCount);
        var results = await client.GetFromJsonAsync<List<LabResultDto>>($"/api/labresults/report/{reportId}");
        Assert.NotNull(results);
        Assert.Equal("Normal", Assert.Single(results).Status);
    }

    [Fact]
    public async Task GetOwner_ReturnsPets_AndAcceptsTheSameBodyBack()
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (ownerId, petId) = await CreateOwnerWithPetAsync(client);

        var response = await client.GetAsync($"/api/owners/{ownerId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        var owner = JsonSerializer.Deserialize<OwnerDetailDto>(body, JsonSerializerOptions.Web);
        Assert.NotNull(owner);
        Assert.Equal(petId, Assert.Single(owner.Pets).Id);

        await UpdateAsync(client, $"/api/owners/{ownerId}", JsonSerializer.Deserialize<JsonElement>(body));
        await UpdateAsync(client, $"/api/pets/{petId}", new
        {
            ownerId,
            name = "Milo",
            species = "Canine",
            breed = "Beagle",
            birthDate = "2022-04-03"
        });
        var pet = await client.GetFromJsonAsync<PetDto>($"/api/pets/{petId}");
        Assert.NotNull(pet);
        Assert.Equal("Beagle", pet.Breed);
    }

    [Theory]
    [InlineData("/api/clinicalnotes", """{"petId":404,"content":"Note"}""", "pet that does not exist")]
    [InlineData("/api/labreports", """{"petId":404,"testType":"CBC"}""", "pet that does not exist")]
    [InlineData("/api/labresults", """{"labReportId":404,"analyteName":"WBC"}""", "lab report that does not exist")]
    public async Task PostRecord_ReturnsBadRequest_WhenItsParentDoesNotExist(
        string path, string json, string expected)
    {
        await using var factory = new CareFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var response = await client.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static async Task<(int OwnerId, int PetId)> CreateOwnerWithPetAsync(HttpClient client)
    {
        var ownerId = await CreateAsync(client, "/api/owners", new
        {
            name = "HTTP Test Owner",
            phone = "555-0199"
        });
        var petId = await CreateAsync(client, "/api/pets", new
        {
            ownerId,
            name = "Milo",
            species = "Canine",
            birthDate = "2022-04-03"
        });
        return (ownerId, petId);
    }

    private static async Task<int> CreateAsync(HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync(path, body);
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"POST {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return await ReadIdAsync(response);
    }

    private static async Task UpdateAsync(HttpClient client, string path, object body)
    {
        var response = await client.PutAsJsonAsync(path, body);
        Assert.True(
            response.StatusCode == HttpStatusCode.NoContent,
            $"PUT {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private static async Task<int> ReadIdAsync(HttpResponseMessage response)
    {
        await using var body = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(body);
        return json.RootElement.GetProperty("id").GetInt32();
    }

    private sealed class CareFlowApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"careflow-http-{Guid.NewGuid()}";
        private readonly InMemoryDatabaseRoot _databaseRoot = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<CareflowDb>>();
                services.RemoveAll<DbContextOptions<CareflowDb>>();
                services.RemoveAll<CareflowDb>();
                services.AddScoped<CareflowDb>(_ =>
                {
                    var options = new DbContextOptionsBuilder<CareflowDb>()
                        .UseInMemoryDatabase(_databaseName, _databaseRoot)
                        .Options;
                    return new HttpTestDb(options);
                });
            });
        }
    }

    private sealed class HttpTestDb(DbContextOptions<CareflowDb> options)
        : CareflowDb(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Owner>().Ignore(owner => owner.OwnerAddress);
            modelBuilder.Entity<Owner>()
                .HasMany(owner => owner.Pets)
                .WithOne(pet => pet.Owner)
                .HasForeignKey(pet => pet.OwnerId);

            modelBuilder.Entity<Pet>()
                .HasMany(pet => pet.ClinicalNotes)
                .WithOne(note => note.Pet)
                .HasForeignKey(note => note.PetId);

            modelBuilder.Entity<Pet>()
                .HasMany(pet => pet.LabReports)
                .WithOne(report => report.Pet)
                .HasForeignKey(report => report.PetId);

            modelBuilder.Entity<LabReport>()
                .HasMany(report => report.Results)
                .WithOne(result => result.Report)
                .HasForeignKey(result => result.LabReportId);
        }
    }
}
