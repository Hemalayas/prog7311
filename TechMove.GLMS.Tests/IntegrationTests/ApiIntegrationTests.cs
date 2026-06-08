// Integration tests — these require the TechMove.GLMS API to be running on http://localhost:5001.
// They are NOT unit tests. Start the API with `dotnet run` (or press F5) before running these.

using System.Net;
using System.Text;
using System.Text.Json;

namespace TechMove.GLMS.Tests.IntegrationTests;

public class ApiIntegrationTests : IDisposable
{
    private readonly HttpClient _client;
    private const string BaseUrl = "http://localhost:5001";

    public ApiIntegrationTests()
    {
        _client = new HttpClient { BaseAddress = new Uri(BaseUrl) };
    }

    // ── Contracts ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetContracts_ReturnsHttpOK()
    {
        var response = await _client.GetAsync("/api/contracts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetContracts_ResponseIsNotNull()
    {
        var response = await _client.GetAsync("/api/contracts");
        var body = await response.Content.ReadAsStringAsync();

        Assert.False(string.IsNullOrWhiteSpace(body));
    }

    // ── Auth ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsToken()
    {
        var payload = JsonSerializer.Serialize(new { username = "admin", password = "Admin@1234" });
        var content = new StringContent(payload, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/auth/login", content);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("token", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_WithInvalidCredentials_Returns401()
    {
        var payload = JsonSerializer.Serialize(new { username = "wrong", password = "wrong" });
        var content = new StringContent(payload, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ── Contracts (auth-gated) ────────────────────────────────────────────────

    [Fact]
    public async Task CreateContract_WithoutAuth_Returns401()
    {
        var payload = JsonSerializer.Serialize(new { title = "Test Contract" });
        var content = new StringContent(payload, Encoding.UTF8, "application/json");

        // No Authorization header — request must be rejected
        var response = await _client.PostAsync("/api/contracts", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ── Clients ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetClients_ReturnsHttpOK()
    {
        var response = await _client.GetAsync("/api/clients");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ── Service Requests ──────────────────────────────────────────────────────

    [Fact(Skip = "Requires seeded data: a contract in Expired status must exist in the database")]
    public async Task CreateServiceRequest_AgainstExpiredContract_Returns400()
    {
        // Expected behaviour: the API must return 400 Bad Request when a service
        // request is submitted against a contract whose status is Expired, because
        // expired contracts cannot accept new service requests (see WorkflowValidationService).
        //
        // To run this test manually:
        //   1. Seed (or manually set) a contract to ContractStatus.Expired in the DB.
        //   2. Obtain a valid bearer token via POST /api/auth/login.
        //   3. Replace <CONTRACT_ID> and <TOKEN> below, then remove the Skip attribute.

        const string expiredContractId = "<CONTRACT_ID>";
        const string bearerToken = "<TOKEN>";

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearerToken);

        var payload = JsonSerializer.Serialize(new
        {
            contractId = expiredContractId,
            description = "Service request against expired contract"
        });
        var content = new StringContent(payload, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/servicerequests", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose() => _client.Dispose();
}
