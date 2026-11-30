using Xunit;

namespace RatScanner.Tests;

public class UpdateVersionTests {
	[Theory]
	[InlineData("3.10.3", "4.0.0-beta", false)]
	[InlineData("v4.0.0", "4.0.0-beta", true)]
	[InlineData("4.1.0", "4.0.0-beta.1", true)]
	[InlineData("4.0.0", "4.0.0", false)]
	[InlineData("4.0.0", "4.0.0-", false)]
	[InlineData("4.0.1-beta", "4.0.0", false)]
	public void ComparesInstalledBetaAgainstStableUpdateFeed(string candidate, string installed, bool expected) {
		Assert.Equal(expected, RatScannerMain.IsNewerVersion(candidate, installed));
	}
}
