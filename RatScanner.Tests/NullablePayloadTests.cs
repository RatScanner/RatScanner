using RatScanner.TarkovDev.Json;
using RatStash;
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
		Assert.Null(tasks["sparse"].Objectives);
		Assert.Null(Assert.Single(tasks["valid"].Objectives!).MarkerItemId);
	}

	[Fact]
	public void TaskLookupSkipsEntriesWithMissingIds() {
		var task = new TarkovTask { Id = "task" };
		var entry = Assert.Single(TaskExtensions.BuildTaskLookup([new TarkovTask(), task]));
		Assert.Equal("task", entry.Key);
		Assert.Same(task, entry.Value);
	}

	[Theory]
	[InlineData("null")]
	[InlineData("{}")]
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
