using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RatScanner.Shared;
using Xunit;

namespace RatScanner.Tests;

public class ImageAvatarTests {
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("https://example.invalid/trader.png")]
	public async Task RendersImageOnlyWhenSourceIsPresent(string? source) {
		await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
		await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
		var html = await renderer.Dispatcher.InvokeAsync(async () => {
			var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> {
				[nameof(ImageAvatar.Source)] = source,
				[nameof(ImageAvatar.Square)] = true,
			});
			var avatar = await renderer.RenderComponentAsync<ImageAvatar>(parameters);
			return avatar.ToHtmlString();
		});

		Assert.Contains("mud-avatar-square", html);
		Assert.Contains("mud-avatar-small", html);
		if (string.IsNullOrEmpty(source)) {
			Assert.DoesNotContain("<img", html);
		} else {
			Assert.Contains($"src=\"{source}\"", html);
		}
	}
}
