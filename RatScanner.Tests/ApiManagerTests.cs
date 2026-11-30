using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using Xunit;

namespace RatScanner.Tests;

public class ApiManagerTests {
	[Fact]
	public async Task DownloadsCompressedContentAndRejectsHttpErrors() {
		byte[] expected = [0, 1, 2, 127, 255];
		using var compressed = new MemoryStream();
		using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true)) {
			gzip.Write(expected);
		}

		var builder = WebApplication.CreateSlimBuilder();
		builder.Logging.ClearProviders();
		builder.WebHost.UseUrls("http://127.0.0.1:0");
		await using var app = builder.Build();
		app.MapGet("/file", (HttpContext context) => {
			context.Response.Headers.ContentEncoding = "gzip";
			return Results.Bytes(compressed.ToArray());
		});
		await app.StartAsync();
		var address = Assert.Single(app.Urls);

		Assert.Equal(expected, ApiManager.GetBytes(address + "/file"));
		var error = Assert.Throws<HttpRequestException>(() => ApiManager.GetBytes(address + "/missing"));
		Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);

		var destination = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".exe");
		Assert.Throws<HttpRequestException>(() => ApiManager.DownloadFile(address + "/missing", destination));
		Assert.False(File.Exists(destination));
	}
}
