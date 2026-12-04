using RatScanner.TarkovDev.Json;
using RatStash;
using System.Collections.Specialized;
using System.IO;
using Xunit;

namespace RatScanner.Tests;

public class NullablePayloadTests {
	[Fact]
	public void TaskCatalogKeepsSparsePayloadsAndSkipsNullEntries() {
		const string response = """
			{"data":{"tasks":{
				"valid":{"id":"task","name":"Test task","objectives":[{"id":"objective"}]},
				"sparse":{"name":"No ID","objectives":null},
				"missing":null
			}}}
			""";

		var tasks = TarkovDevAPI.DeserializeKeyedResponse<TarkovTask>("tasks", response);
		Assert.Equal(2, tasks.Count);
		Assert.DoesNotContain("missing", tasks.Keys);
		Assert.Empty(tasks["sparse"].Objectives);
		Assert.Null(Assert.Single(tasks["valid"].Objectives).MarkerItemId);
	}

	[Fact]
	public void TaskLookupSkipsEntriesWithMissingIds() {
		var task = new TarkovTask { Id = "task" };
		var entry = Assert.Single(TaskExtensions.BuildTaskLookup([new TarkovTask(), task]));
		Assert.Equal("task", entry.Key);
		Assert.Same(task, entry.Value);
	}

	[Fact]
	public void OfflineCacheReadsTheCurrentWriterFormatWithClrPropertyNames() {
		TarkovTask?[] entries = [null, new TarkovTask { Id = "task", TraderId = "trader" }];
		var cached = System.Text.Json.JsonSerializer.Serialize(entries, new System.Text.Json.JsonSerializerOptions {
			IgnoreReadOnlyProperties = true,
		});

		var task = Assert.Single(TarkovDevAPI.DeserializeCachedResponse<TarkovTask>(cached)!);
		Assert.Equal("task", task.Id);
		Assert.Equal("trader", task.TraderId);
	}

	[Fact]
	public void OfflineCacheRetainsCompatibilityWithLegacyKeyedPayloads() {
		const string cached = """{"data":{"task":{"id":"task","trader":"trader"},"missing":null}}""";

		var task = Assert.Single(TarkovDevAPI.DeserializeCachedResponse<TarkovTask>(cached)!);
		Assert.Equal("task", task.Id);
		Assert.Equal("trader", task.TraderId);
	}

	[Theory]
	[InlineData("null")]
	[InlineData("{}")]
	[InlineData("[]")]
	[InlineData("{")]
	[InlineData("""{"access_token":"test-access","refresh_token":null}""")]
	[InlineData("""{"access_token":"","refresh_token":"test-refresh"}""")]
	public void IncompleteTokenResponsesDoNotProduceTokens(string response) {
		Assert.Null(OAuth2.ParseTokenResponse(response));
	}

	[Fact]
	public void CompleteTokenResponsePreservesBothValues() {
		var token = OAuth2.ParseTokenResponse("""{"access_token":"test-access","refresh_token":"test-refresh"}""");

		Assert.NotNull(token);
		Assert.Equal("test-access", token.AccessToken);
		Assert.Equal("test-refresh", token.RefreshToken);
	}

	[Theory]
	[InlineData("code", "expected", null, "code")]
	[InlineData("code", "mismatch", null, null)]
	[InlineData("code", null, null, null)]
	[InlineData(" ", "expected", null, null)]
	[InlineData("code", "expected", "access_denied", null)]
	public void AuthorizationCallbackRequiresMatchingStateAndCode(
		string code, string? state, string? error, string? expectedCode
	) {
		var query = new NameValueCollection { ["code"] = code, ["state"] = state, ["error"] = error };

		Assert.Equal(expectedCode, OAuth2.ReadAuthorizationCode(query, "expected"));
	}

	[Fact]
	public void InvalidProgressEntriesDoNotDiscardLaterRecords() {
		var directory = Directory.CreateTempSubdirectory();
		try {
			File.WriteAllText(Path.Combine(directory.FullName, "localprogress.json"), """
				{"pvp":{
					"traders":{"bad":null,"trader":{"level":2,"reputation":0.5}},
					"taskObjectives":{"bad":null,"objective":{"complete":true,"count":3}},
					"taskCompletions":{"bad":null,"task":{"complete":true}}
				}}
				""");

			var progress = new LocalProgressStore(directory.FullName).GetProgress(GameMode.Regular);
			Assert.Equal(2, Assert.Single(progress.Traders).Level);
			Assert.Equal(3, Assert.Single(progress.TaskObjectives).Count);
			Assert.True(Assert.Single(progress.Tasks).Complete);
		} finally {
			directory.Delete(recursive: true);
		}
	}
}
