using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace RatScanner;

internal static class OAuth2 {
	private static readonly HttpClient HttpClient = new();

	internal class Client {
		internal required string DisplayName;
		internal required string Id;
		internal required string AuthorizationEndpoint;
		internal required string TokenEndpoint;
		internal required string RedirectUri;
		internal required string Scope;
	}

	internal class Token {
		internal required string AccessToken;
		internal required string RefreshToken;
	}

	internal static async Task<Token?> DoOAuthAsync(Client client) {
		// Generates state and PKCE values
		var state = GenerateRandomDataBase64url(32);
		var codeVerifier = GenerateRandomDataBase64url(32);
		var codeChallenge = Base64UrlEncodeNoPadding(Sha256Ascii(codeVerifier));

		// Creates an HttpListener to listen for requests on the redirect URI
		using HttpListener http = new();
		http.Prefixes.Add(client.RedirectUri);
		Logger.LogInfo("Listening..");
		http.Start();

		// Creates the OAuth 2.0 authorization request
		var authorizationRequest = string.Format("{0}?response_type=code&scope={1}&redirect_uri={2}&client_id={3}&state={4}&code_challenge={5}&code_challenge_method=S256",
			client.AuthorizationEndpoint,
			client.Scope,
			client.RedirectUri,
			client.Id,
			state,
			codeChallenge);

		// Opens request in the browser
		ProcessStartInfo psi = new() {
			FileName = authorizationRequest,
			UseShellExecute = true,
		};
		_ = Process.Start(psi);

		// Waits for the OAuth authorization response
		var context = await http.GetContextAsync();

		// Sends an HTTP response to the browser
		var response = context.Response;
		var responseString = "<html><body><h1>You can close this window now.</h1></body></html>";
		var buffer = Encoding.UTF8.GetBytes(responseString);
		response.ContentLength64 = buffer.Length;
		var responseOutput = response.OutputStream;
		await responseOutput.WriteAsync(buffer);
		responseOutput.Close();
		http.Stop();
		Logger.LogInfo("HTTP server stopped.");

		var code = ReadAuthorizationCode(context.Request.QueryString, state);
		if (code is null) {
			Logger.LogWarning("OAuth authorization did not return a valid callback.");
			return null;
		}

		// Starts the code exchange at the Token Endpoint
		return await ExchangeCodeForTokensAsync(client, code, codeVerifier);
	}

	internal static string? ReadAuthorizationCode(NameValueCollection query, string expectedState) {
		var code = query.Get("code");
		return query.Get("error") is null && !string.IsNullOrWhiteSpace(code)
			&& string.Equals(query.Get("state"), expectedState, StringComparison.Ordinal) ? code : null;
	}

	private static async Task<Token?> ExchangeCodeForTokensAsync(Client client, string code, string codeVerifier) {
		Logger.LogInfo("Exchanging code for tokens...");

		FormUrlEncodedContent content = new([
			new("grant_type", "authorization_code"),
			new("code", code),
			new("redirect_uri", client.RedirectUri),
			new("client_id", client.Id),
			new("code_verifier", codeVerifier)
		]);
		return await RequestTokensAsync(client, content);
	}

	internal static async Task<Token?> ExchangeRefreshTokenForTokensAsync(Client client, Token token) {
		Logger.LogInfo("Exchanging refresh token for tokens...");

		FormUrlEncodedContent content = new([
			new("grant_type", "refresh_token"),
			new("refresh_token", token.RefreshToken),
			new("client_id", client.Id),
		]);
		return await RequestTokensAsync(client, content);
	}

	private static async Task<Token?> RequestTokensAsync(Client client, FormUrlEncodedContent content) {
		using HttpRequestMessage request = new() {
			Method = HttpMethod.Post,
			RequestUri = new Uri(client.TokenEndpoint),
			Headers = {
				{ "ContentType", $"application/x-www-form-urlencoded" },
			},
			Content = content,
		};
		using var response = await HttpClient.SendAsync(request);

		if (!response.IsSuccessStatusCode) {
			Logger.LogWarning($"OAuth token exchange failed with HTTP {(int)response.StatusCode}.");
			return null;
		}

		return ParseTokenResponse(await response.Content.ReadAsStringAsync());
	}

	internal static Token? ParseTokenResponse(string responseText) {
		Dictionary<string, string?>? tokens;
		try {
			tokens = JsonConvert.DeserializeObject<Dictionary<string, string?>>(responseText);
		} catch (JsonException) {
			return null;
		}
		if (tokens == null
			|| !tokens.TryGetValue("access_token", out var accessToken) || string.IsNullOrWhiteSpace(accessToken)
			|| !tokens.TryGetValue("refresh_token", out var refreshToken) || string.IsNullOrWhiteSpace(refreshToken)) {
			return null;
		}

		return new Token { AccessToken = accessToken, RefreshToken = refreshToken };
	}

	/// <summary>
	/// Returns URI-safe data with a given input length.
	/// </summary>
	/// <param name="length">Input length (nb. output will be longer)</param>
	private static string GenerateRandomDataBase64url(int length) {
		var bytes = RandomNumberGenerator.GetBytes(length);
		return Base64UrlEncodeNoPadding(bytes);
	}

	/// <summary>
	/// Returns the SHA256 hash of the input string, which is assumed to be ASCII.
	/// </summary>
	private static byte[] Sha256Ascii(string text) {
		var bytes = Encoding.ASCII.GetBytes(text);
		return SHA256.HashData(bytes);
	}

	/// <summary>
	/// Base64url no-padding encodes the given input buffer.
	/// </summary>
	private static string Base64UrlEncodeNoPadding(byte[] buffer) {
		var base64 = Convert.ToBase64String(buffer);

		// Converts base64 to base64url.
		base64 = base64.Replace("+", "-");
		base64 = base64.Replace("/", "_");
		// Strips padding.
		base64 = base64.Replace("=", "");

		return base64;
	}
}
