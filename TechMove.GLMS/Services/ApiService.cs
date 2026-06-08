using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TechMove.GLMS.Models;

namespace TechMove.GLMS.Services;

public class ApiService
{
    private readonly HttpClient _http;
    private readonly ApiTokenStore _tokenStore;
    private readonly IConfiguration _config;
    private static readonly SemaphoreSlim _loginLock = new(1, 1);

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiService(HttpClient http, ApiTokenStore tokenStore, IConfiguration config)
    {
        _http = http;
        _tokenStore = tokenStore;
        _config = config;
    }

    private async Task EnsureAuthenticatedAsync()
    {
        if (_tokenStore.Token is not null)
            return;

        await _loginLock.WaitAsync();
        try
        {
            if (_tokenStore.Token is not null)
                return;

            var credentials = new
            {
                username = _config["ApiCredentials:Username"],
                password = _config["ApiCredentials:Password"]
            };

            var content = new StringContent(JsonSerializer.Serialize(credentials), Encoding.UTF8, "application/json");
            var response = await _http.PostAsync("/api/auth/login", content);

            if (response.IsSuccessStatusCode)
            {
                var json = await JsonSerializer.DeserializeAsync<JsonElement>(
                    await response.Content.ReadAsStreamAsync());
                _tokenStore.Token = json.GetProperty("token").GetString();
            }
        }
        finally
        {
            _loginLock.Release();
        }
    }

    private async Task<HttpRequestMessage> BuildRequestAsync(HttpMethod method, string url)
    {
        await EnsureAuthenticatedAsync();
        var request = new HttpRequestMessage(method, url);
        if (_tokenStore.Token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _tokenStore.Token);
        return request;
    }

    private static StringContent JsonBody<T>(T value) =>
        new(JsonSerializer.Serialize(value, _jsonOptions), Encoding.UTF8, "application/json");

    private static async Task<T?> DeserializeAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) return default;
        return await JsonSerializer.DeserializeAsync<T>(
            await response.Content.ReadAsStreamAsync(), _jsonOptions);
    }

    // ── Clients ────────────────────────────────────────────────────────────────

    public async Task<List<Client>> GetClientsAsync()
    {
        var req = await BuildRequestAsync(HttpMethod.Get, "/api/clients");
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<List<Client>>(res) ?? [];
    }

    public async Task<Client?> GetClientAsync(int id)
    {
        var req = await BuildRequestAsync(HttpMethod.Get, $"/api/clients/{id}");
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<Client>(res);
    }

    public async Task<Client?> CreateClientAsync(Client client)
    {
        var req = await BuildRequestAsync(HttpMethod.Post, "/api/clients");
        req.Content = JsonBody(client);
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<Client>(res);
    }

    public async Task<bool> UpdateClientAsync(int id, Client client)
    {
        var req = await BuildRequestAsync(HttpMethod.Put, $"/api/clients/{id}");
        req.Content = JsonBody(client);
        var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteClientAsync(int id)
    {
        var req = await BuildRequestAsync(HttpMethod.Delete, $"/api/clients/{id}");
        var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode;
    }

    // ── Contracts ──────────────────────────────────────────────────────────────

    public async Task<List<Contract>> GetContractsAsync(string? status = null, DateTime? startDate = null, DateTime? endDate = null)
    {
        var query = new List<string>();
        if (status is not null) query.Add($"status={Uri.EscapeDataString(status)}");
        if (startDate is not null) query.Add($"startDate={startDate.Value:yyyy-MM-dd}");
        if (endDate is not null) query.Add($"endDate={endDate.Value:yyyy-MM-dd}");

        var url = "/api/contracts" + (query.Count > 0 ? "?" + string.Join("&", query) : "");
        var req = await BuildRequestAsync(HttpMethod.Get, url);
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<List<Contract>>(res) ?? [];
    }

    public async Task<Contract?> GetContractAsync(int id)
    {
        var req = await BuildRequestAsync(HttpMethod.Get, $"/api/contracts/{id}");
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<Contract>(res);
    }

    public async Task<Contract?> CreateContractAsync(Contract contract)
    {
        var req = await BuildRequestAsync(HttpMethod.Post, "/api/contracts");
        req.Content = JsonBody(contract);
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<Contract>(res);
    }

    public async Task<bool> UpdateContractAsync(int id, Contract contract)
    {
        var req = await BuildRequestAsync(HttpMethod.Put, $"/api/contracts/{id}");
        req.Content = JsonBody(contract);
        var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode;
    }

    public async Task<bool> UpdateContractStatusAsync(int id, ContractStatus status)
    {
        var req = await BuildRequestAsync(HttpMethod.Patch, $"/api/contracts/{id}/status");
        req.Content = JsonBody(new { status });
        var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteContractAsync(int id)
    {
        var req = await BuildRequestAsync(HttpMethod.Delete, $"/api/contracts/{id}");
        var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode;
    }

    // ── Service Requests ───────────────────────────────────────────────────────

    public async Task<List<ServiceRequest>> GetServiceRequestsAsync(int? contractId = null)
    {
        var url = contractId.HasValue
            ? $"/api/servicerequests?contractId={contractId}"
            : "/api/servicerequests";
        var req = await BuildRequestAsync(HttpMethod.Get, url);
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<List<ServiceRequest>>(res) ?? [];
    }

    public async Task<ServiceRequest?> CreateServiceRequestAsync(ServiceRequest sr)
    {
        var req = await BuildRequestAsync(HttpMethod.Post, "/api/servicerequests");
        req.Content = JsonBody(sr);
        var res = await _http.SendAsync(req);
        return await DeserializeAsync<ServiceRequest>(res);
    }
}
