using MetApi.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Text.Json;

namespace MetApiTests;

/// <summary>
/// Integration tests for MetApi backend web-api project. WebApplicationFactory hosts the api in-memory for testing.
/// </summary>
public class MetDataControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    readonly HttpClient _client;

    public MetDataControllerTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
        _client.BaseAddress = new Uri("https://localhost:7200/api/");
    }

    static HttpRequestMessage GetRequestWithKey(string url)
    {
        HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.Accept.Add(new("application/json"));
        // TODO ThoBa: do not expose key value in git repo -> store as asp.net user secret in dev!
        request.Headers.Add("MET-API-KEY", "2B4851FB-8ABC-4CAC-A230-562033BDD237");
        return request;
    }

    /// <summary>
    /// Verify that call to api/MetData/Ping returns 200 (endpoint not secured by Authorize)
    /// </summary>
    [Fact]
    public async Task GetPingEndpoint_ReturnSuccess()
    {
        HttpResponseMessage response = await _client.GetAsync("MetData/Ping");
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
    }

    /// <summary>
    /// Verify that call to MetData/GetWindDataset returns 401 when called without api key (endpoint secured)
    /// </summary>
    [Fact]
    public async Task GetDatasetEndpoint_ReturnUnauthorized()
    {
        HttpResponseMessage response = await _client.GetAsync("MetData/GetWindDataset/1");
        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// Verify that call to MetData/GetWindDataset returns 200 when called with api key (endpoint secured)
    /// </summary>
    [Fact]
    public async Task GetDatasetEndpoint_ReturnSuccess()
    {
        HttpResponseMessage response = await _client.SendAsync(GetRequestWithKey("MetData/GetWindDataset/1"));
        Assert.True(response.IsSuccessStatusCode);
    }

    /// <summary>
    /// Verify that call to MetData/GetWindDataset returns 200 and valid dataset containing 1 row for one station
    /// </summary>
    [Fact]
    public async Task GetValidDataset_ReturnSuccess()
    {
        HttpResponseMessage response = await _client.SendAsync(GetRequestWithKey("MetData/GetWindDataset/1/188790"));
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        Assert.NotEmpty(json);
        MetDatasetRow[]? dataset = JsonSerializer.Deserialize<MetDatasetRow[]>(json);
        Assert.NotNull(dataset);
        Assert.Single(dataset);
    }
}