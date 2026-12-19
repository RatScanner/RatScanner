using Newtonsoft.Json;
using RatScanner.TarkovDev.Json;
using System.Net.Http;
using Xunit;

namespace RatScanner.Tests;

public class StartupCatalogTests {
	[Theory]
	[InlineData(true, 2)]
	[InlineData(false, 1)]
	public void FailedColdStartCanRetryOrCancel(bool retry, int expectedAttempts) {
		var updates = 0;
		var attempts = 0;
		var prompts = 0;
		var offline = new HttpRequestException("Game data unavailable");

		var ready = App.TryLoadStartupCatalog(
			() => updates++,
			() => false,
			() => ++attempts == 1 ? Task.FromException(new AggregateException(offline)) : Task.CompletedTask,
			error => {
				prompts++;
				Assert.Same(offline, Assert.Single(error.InnerExceptions));
				return retry;
			});

		Assert.Equal(1, updates);
		Assert.Equal(retry, ready);
		Assert.Equal(expectedAttempts, attempts);
		Assert.Equal(1, prompts);
	}

	[Theory]
	[InlineData("[]")]
	[InlineData("[null]")]
	[InlineData("""{"data":{}}""")]
	public void EmptyItemCacheIsRejected(string json) {
		Assert.Throws<JsonSerializationException>(() => TarkovDevAPI.DeserializeCachedResponse<Item>(json));
	}

	[Theory]
	[InlineData("""{"data":{}}""")]
	[InlineData("""{"data":{"items":null}}""")]
	[InlineData("""{"data":{"items":{}}}""")]
	[InlineData("""{"data":{"items":{"id":null}}}""")]
	public void EmptyItemResponseIsRejected(string json) {
		Assert.Throws<JsonSerializationException>(() => TarkovDevAPI.DeserializeKeyedResponse<Item>("items", json));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void UpdatesRunBeforeCatalogAccess(bool cached) {
		var checkedForUpdates = false;
		Assert.True(App.TryLoadStartupCatalog(
			() => checkedForUpdates = true,
			() => { Assert.True(checkedForUpdates); return cached; },
			() => Task.CompletedTask,
			_ => throw new InvalidOperationException("A successful load must not prompt.")));
	}
}
