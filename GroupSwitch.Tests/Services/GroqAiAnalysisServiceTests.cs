using System.Net;
using System.Text;
using System.Text.Json;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.Extensions.Configuration;

namespace GroupSwitch.Tests.Services;

/// <summary>
/// Tests of the real Groq JSON parsing/normalization code with an in-memory
/// HTTP handler. No network connection or paid API call is made.
/// </summary>
public class GroqAiAnalysisServiceTests
{
    private const string ValidAnalysis = """
        {
          "summary": "L'étudiant souhaite changer de groupe.",
          "preferences": ["Éviter le mercredi après-midi"],
          "hardConstraints": ["Pouvoir suivre ses cours"],
          "mentionedActivities": ["Méthodo et programmation I"],
          "requiredActivities": ["Méthodo et programmation I"],
          "uncertainties": [],
          "timePreferences": [
            {
              "kind": "avoid", "day": "Wednesday",
              "startTime": "12:00", "endTime": "18:00", "mandatory": false
            }
          ]
        }
        """;

    [Fact]
    public async Task Analyze_ValidStructuredResponse_ExtractsExpectedFields()
    {
        using var db = TestDbContextFactory.Create();
        using var http = CreateHttpClient(ValidAnalysis);
        var service = MakeService(http, db);

        var result = await service.AnalyzeAsync(
            "Je voudrais éviter le mercredi après-midi.");

        Assert.Contains("mercredi", result.Preferences[0], StringComparison.OrdinalIgnoreCase);
        Assert.Single(result.TimePreferences);
        Assert.Equal("avoid", result.TimePreferences[0].Kind);
        Assert.Equal("Wednesday", result.TimePreferences[0].Day);
        Assert.False(result.TimePreferences[0].Mandatory);
        Assert.Equal("Méthodo et programmation I", result.RequiredActivities[0]);
    }

    [Fact]
    public async Task Analyze_MalformedJson_IsRejectedWithJsonException()
    {
        using var db = TestDbContextFactory.Create();
        using var http = CreateHttpClient("{ not valid JSON");
        var service = MakeService(http, db);

        await Assert.ThrowsAsync<JsonException>(() =>
            service.AnalyzeAsync("Je voudrais changer de groupe."));
    }

    [Fact]
    public async Task Analyze_InvalidFieldType_IsRejectedWithJsonException()
    {
        using var db = TestDbContextFactory.Create();
        var content = ValidAnalysis.Replace(
            "\"timePreferences\": [", "\"timePreferences\": \"not an array\", \"unused\": [");
        // 'unused' is a harmless extra property, but timePreferences is not an array.
        using var http = CreateHttpClient(content);
        var service = MakeService(http, db);

        await Assert.ThrowsAsync<JsonException>(() =>
            service.AnalyzeAsync("Je voudrais changer de groupe."));
    }

    [Fact]
    public async Task Analyze_BlankSummary_IsRejectedWithJsonException()
    {
        using var db = TestDbContextFactory.Create();
        var content = ValidAnalysis.Replace(
            "L'étudiant souhaite changer de groupe.", "   ");
        using var http = CreateHttpClient(content);
        var service = MakeService(http, db);

        await Assert.ThrowsAsync<JsonException>(() =>
            service.AnalyzeAsync("Je voudrais changer de groupe."));
    }

    [Fact]
    public async Task Analyze_FragmentedCourseTitle_RestoresExactRegisteredTitle()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
        db.Activities.Add(new Activity
        {
            Id = 1,
            Name = "Méthodo et programmation I",
            StudyBlockId = 1
        });
        await db.SaveChangesAsync();

        const string groqResponse = """
            {
              "summary": "Changement souhaité",
              "preferences": [],
              "hardConstraints": ["Méthodo"],
              "mentionedActivities": ["Méthodo", "programmation I"],
              "requiredActivities": ["programmation I"],
              "uncertainties": [],
              "timePreferences": []
            }
            """;
        using var http = CreateHttpClient(groqResponse);
        var service = MakeService(http, db);

        var result = await service.AnalyzeAsync(
            "Je dois absolument suivre Méthodo et programmation I.");

        Assert.Single(result.MentionedActivities);
        Assert.Equal("Méthodo et programmation I", result.MentionedActivities[0]);
        Assert.Single(result.RequiredActivities);
        Assert.Equal("Méthodo et programmation I", result.RequiredActivities[0]);
        Assert.Contains(result.HardConstraints,
            value => value.Contains("Méthodo et programmation I"));
    }

    [Fact]
    public async Task Analyze_HttpServiceUnavailable_ThrowsControlledException()
    {
        using var db = TestDbContextFactory.Create();
        using var http = new HttpClient(new FakeGroqHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var service = MakeService(http, db);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.AnalyzeAsync("Je voudrais changer de groupe."));
    }

    private static GroqAiAnalysisService MakeService(
        HttpClient http,
        GroupSwitch.Data.Context.GroupSwitchDbContext db)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Groq:ApiKey"] = "fake-test-key-do-not-use",
                ["Groq:BaseUrl"] = "https://groq.example.invalid/openai/v1",
                ["Groq:Model"] = "test-model"
            })
            .Build();
        return new GroqAiAnalysisService(http, config, db);
    }

    private static HttpClient CreateHttpClient(string analysisJson)
    {
        // Simulate the *real* Groq /chat/completions response envelope.
        var envelope = JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { content = analysisJson } } }
        });

        return new HttpClient(new FakeGroqHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(envelope, Encoding.UTF8, "application/json")
            }));
    }

    private sealed class FakeGroqHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _reply;

        public FakeGroqHandler(Func<HttpRequestMessage, HttpResponseMessage> reply)
            => _reply = reply;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_reply(request));
    }
}
