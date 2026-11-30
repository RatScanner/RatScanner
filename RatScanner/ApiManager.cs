using Newtonsoft.Json;
using RatScanner.FetchModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using static RatScanner.OAuth2;

namespace RatScanner;

public static class ApiManager {
	private static readonly HttpClient HttpClient = new(new HttpClientHandler {
		AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
	});

	public enum ResourceType {
		ClientVersion,
		ClientForceUpdateVersions,
		DownloadLink,
		PatreonLink,
		GithubLink,
		DiscordLink,
		FAQLink,
		UpdaterLink,
	}

	private static readonly Dictionary<ResourceType, string> ResCache = [];

	// Official RatScanner API URL
	private const string BaseUrl = "https://api.ratscanner.com/v3";

	internal static async Task<Token?> ExchangeRefreshTokenForTokensAsync(Client client, Token token) {
		Logger.LogInfo("Exchanging refresh token for tokens...");

		var content = JsonContent.Create(new { client_id = client.Id, refresh_token = token.RefreshToken });
		using HttpRequestMessage request = new() {
			Method = HttpMethod.Post,
			RequestUri = new Uri($"{BaseUrl}/oauth/refresh"),
			Content = content,
		};

		using var response = await HttpClient.SendAsync(request);
		var responseText = await response.Content.ReadAsStringAsync();

		if (!response.IsSuccessStatusCode) {
			Logger.LogWarning($"STATUS CODE: {response.StatusCode}");
			Logger.LogInfo($"Content: {responseText}");
			return null;
		}

		return ParseTokenResponse(responseText);
	}

	public static string GetResource(ResourceType resource) {
		if (ResCache.TryGetValue(resource, out var value)) return value;

		var resPath = resource.GetResourcePath();

		try {
			Logger.LogInfo($"Loading resource \"{resPath}\"...");
			var json = GetString($"{BaseUrl}/res/{resPath}");
			var resourceValue = JsonConvert.DeserializeObject<Resource>(json)?.Value ?? throw new NullReferenceException();
			ResCache.Add(resource, resourceValue);
			return resourceValue;
		} catch (Exception e) {
			Logger.LogError($"Loading of resource \"{resPath}\" failed.", e);
			return "[Loading failed]";
		}
	}

	public static void DownloadFile(string url, string destination) {
		try {
			Logger.LogInfo($"Downloading file \"{url}\"...");
			var contents = GetBytes(url);
			File.WriteAllBytes(destination, contents);
		} catch (Exception e) {
			Logger.LogError($"Downloading of file \"{url}\" failed.", e);
		}
	}

	private static HttpResponseMessage GetResponse(string url) {
		using var request = new HttpRequestMessage(HttpMethod.Get, url);
		request.Headers.UserAgent.ParseAdd($"RatScanner-Client/{RatConfig.Version}");
		return HttpClient.Send(request);
	}

	internal static byte[] GetBytes(string url) {
		using var response = GetResponse(url);
		response.EnsureSuccessStatusCode();
		return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
	}

	private static string GetString(string url) {
		using var response = GetResponse(url);
		response.EnsureSuccessStatusCode();
		return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
	}

	public static string GetResourcePath(this ResourceType resourceType) {
		return resourceType switch {
			ResourceType.ClientVersion => "RSClientVersion",
			ResourceType.ClientForceUpdateVersions => "RSClientForceUpdateVersions",
			ResourceType.DownloadLink => "RSDownloadLink",
			ResourceType.PatreonLink => "RSPatreonLink",
			ResourceType.GithubLink => "RSGithubLink",
			ResourceType.DiscordLink => "RSDiscordLink",
			ResourceType.FAQLink => "RSFAQLink",
			ResourceType.UpdaterLink => "RSUpdaterLink",
			_ => throw new NotImplementedException(),
		};
	}
}
