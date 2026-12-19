using System.Net.Http;
using Xunit;

namespace RatScanner.Tests;

public class StartupCatalogTests {
	[Theory]
	[InlineData(true, 2)]
	[InlineData(false, 1)]
	public void FailedColdStartCanRetryOrCancel(bool retry, int expectedAttempts) {
		var attempts = 0;
		var prompts = 0;
		var offline = new HttpRequestException("Game data unavailable");

		var ready = App.TryLoadStartupCatalog(
			() => ++attempts == 1 ? Task.FromException(new AggregateException(offline)) : Task.CompletedTask,
			error => {
				prompts++;
				Assert.Same(offline, Assert.Single(error.InnerExceptions));
				return retry;
			});

		Assert.Equal(retry, ready);
		Assert.Equal(expectedAttempts, attempts);
		Assert.Equal(1, prompts);
	}

	[Fact]
	public void SuccessfulColdStartDoesNotPrompt() {
		Assert.True(App.TryLoadStartupCatalog(
			() => Task.CompletedTask,
			_ => throw new InvalidOperationException("A successful load must not prompt.")));
	}
}
