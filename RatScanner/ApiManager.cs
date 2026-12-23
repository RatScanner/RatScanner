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

		if (!response.IsSuccessStatusCode) {
			Logger.LogWarning($"OAuth refresh failed with HTTP {(int)response.StatusCode}.");
			return null;
		}

		return ParseTokenResponse(await response.Content.ReadAsStringAsync());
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
		} catch (Exception e) when (resource == ResourceType.ClientVersion) {
			Logger.LogWarning("Update feed unavailable, skipping the version check.", e);
			return string.Empty;
		} catch (Exception e) {
			Logger.LogError($"Loading of resource \"{resPath}\" failed.", e);
			return "[Loading failed]";
		}
	}

	public static void DownloadFile(string url, string destination) {
		Logger.LogInfo($"Downloading file \"{url}\"...");
		var contents = GetBytes(url);
		File.WriteAllBytes(destination, contents);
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
