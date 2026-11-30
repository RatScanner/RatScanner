using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace RatScanner;

internal static class Logger {
	private static readonly Lock SyncObject = new();

	private static readonly ConcurrentQueue<string> Backlog = new();
	private static int _processingBacklog;

	private static bool Crashed = false;

	/// <summary>
	/// How prominent a <see cref="Notify"/> message should be shown. Levels are
	/// ordered so a subscriber can decide its own threshold.
	/// </summary>
	internal enum NotifyLevel {
		Info,
		Success,
		Warning,
	}

	/// <summary>
	/// Raised for messages sent through <see cref="Notify"/>, so background work
	/// can surface something in the UI without knowing anything about Blazor.
	/// </summary>
	/// <remarks>
	/// Callers run on whichever thread produced the log line, which for log
	/// tracking is a file watcher. Subscribers must marshal to the UI thread
	/// themselves. Handlers that throw are ignored so a broken subscriber cannot
	/// stop the others or unwind the code that logged.
	/// </remarks>
	internal static event Action<NotifyLevel, string>? Notified;

	internal static void LogInfo(string message) {
		AppendToLog("[Info]  " + message);
	}

	internal static void LogWarning(string message, Exception? e = null) {
		AppendToLog("[Warning] " + message);
		if (e != null) AppendToLog(e.ToString());
	}

	internal static void LogError(Exception e) {
		var message = e.GetBaseException().GetBaseException();
		LogError(message.Message, e);
	}

	internal static void LogError(string message, Exception? e = null) {
		if (Crashed) return;
		Crashed = true;

		// Log the error
		var logMessage = "[Error] " + message;
		string divider = new('-', 20);
		if (e != null) logMessage += $"\n {divider} \n {e}";
		else logMessage += $"\n {divider} \n {Environment.StackTrace}";
		AppendToLog(logMessage);

		// Setup info box
		var title = "RatScanner " + RatConfig.Version;

		// Ask to open FAQ
		var faqBoxMessage = message + "\n\nThe FAQ will probably help with that.\nDo you want to open it now?";
		var faqBoxResult = MessageBox.Show(faqBoxMessage, title, MessageBoxButton.YesNo, MessageBoxImage.Error);
		if (faqBoxResult == MessageBoxResult.Yes) OpenFAQ(message);

		// Ask for git issue creation
		var gitBoxMessage = "Would you like to create a issue on GitHub?";
		var gitBoxResult = MessageBox.Show(gitBoxMessage, title, MessageBoxButton.YesNo, MessageBoxImage.Question);
		if (gitBoxResult == MessageBoxResult.Yes) CreateGitHubIssue(message, e);

		// Exit after error is handled
		Environment.Exit(0);
	}

	internal static void LogDebugBitmap(Bitmap bitmap, string fileName = "bitmap") {
		if (RatConfig.LogDebug) bitmap.Save(GetUniquePath(RatConfig.Paths.Debug, fileName, ".png"));
	}

	internal static void LogDebug(string message = "", [CallerLineNumber] int lineNumber = 0, [CallerMemberName] string caller = "") {
		if (!RatConfig.LogDebug) return;
		message = $"{caller}:{lineNumber} -> {message}";
		AppendToLog("[Debug] " + message);
	}

	internal static void ShowMessage(string message, string? title = null) {
		LogInfo(message);
		_ = MessageBox.Show(message, title ?? ("Rat Scanner " + RatConfig.Version), MessageBoxButton.OK, MessageBoxImage.Information);
	}

	/// <summary>
	/// Records a message worth showing in the UI and raises <see cref="Notified"/>.
	/// Goes to the log like any other line, so nothing is lost if no UI is up.
	/// </summary>
	internal static void Notify(NotifyLevel level, string message) {
		switch (level) {
			case NotifyLevel.Success:
				LogInfo(message);
				break;
			case NotifyLevel.Warning:
				LogWarning(message);
				break;
			default:
				LogInfo(message);
				break;
		}

		var handlers = Notified;
		if (handlers == null) return;

		foreach (var handler in handlers.GetInvocationList()) {
			try {
				((Action<NotifyLevel, string>)handler)(level, message);
			} catch (Exception e) {
				LogWarning("A notification handler threw.", e);
			}
		}
	}

	internal static void ShowWarning(string message, string? title = null) {
		LogWarning(message);
		_ = MessageBox.Show(message, title ?? ("Rat Scanner " + RatConfig.Version), MessageBoxButton.OK, MessageBoxImage.Warning);
	}

	private static string GetUniquePath(string basePath, string fileName, string extension) {
		fileName = fileName.Replace(' ', '_');

		var index = 0;
		var uniquePath = Path.Combine(basePath, fileName + index + extension);

		while (File.Exists(uniquePath)) {
			index += 1;
			uniquePath = Path.Combine(basePath, fileName + index + extension);
		}

		_ = Directory.CreateDirectory(Path.GetDirectoryName(uniquePath) ?? throw new NullReferenceException());
		return uniquePath;
	}

	private static void AppendToLog(string content) {
		var text = "[" + DateTime.UtcNow.ToUniversalTime().TimeOfDay + "] > " + content + "\n";
		Backlog.Enqueue(text);
		if (Interlocked.CompareExchange(ref _processingBacklog, 1, 0) == 0)
			_ = Task.Run(ProcessBacklog);
	}

	private static void AppendToLogRaw(string text) {
		Debug.WriteLine(text);
		try {
			File.AppendAllText(RatConfig.Paths.LogFile, text, Encoding.UTF8);
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
			// Keep the drain worker available when the log file cannot be written.
			Debug.WriteLine(e);
		}
	}

	private static void ProcessBacklog() {
		while (true) {
			lock (SyncObject) {
				var batch = new StringBuilder();
				while (Backlog.TryDequeue(out var entry)) batch.Append(entry);
				if (batch.Length > 0) AppendToLogRaw(batch.ToString());
			}

			// Release ownership before checking for entries queued while this worker was active.
			Interlocked.Exchange(ref _processingBacklog, 0);
			if (Backlog.IsEmpty || Interlocked.CompareExchange(ref _processingBacklog, 1, 0) != 0)
				return;
		}
	}

	internal static void Clear() {
		lock (SyncObject) {
			File.Delete(RatConfig.Paths.LogFile);
			while (Backlog.TryDequeue(out _)) { }
		}
	}

	internal static void ClearMats(string pattern = "*.png") {
		var files = Directory.GetFiles(RatConfig.Paths.Data, pattern);
		foreach (var file in files) File.Delete(file);
	}

	internal static void ClearDebugMats() {
		if (!Directory.Exists(RatConfig.Paths.Debug)) return;

		var files = Directory.GetFiles(RatConfig.Paths.Debug, "*.png");
		foreach (var file in files)
			try {
				File.Delete(file);
			} catch (Exception) {
				LogDebug("Exception while deleting debug mats.");
			}
	}

	private static void OpenFAQ(string message) {
		// Remove everything after ':' which is commonly a path
		message = message.Split(':')[0];
		var url = ApiManager.GetResource(ApiManager.ResourceType.FAQLink);
		url += "#:~:text=" + WebUtility.HtmlEncode(message);
		OpenURL(url);
	}

	private static void CreateGitHubIssue(string message, Exception? e) {
		var body = "**Error**\n" + message + "\n";
		if (e != null) body += "```\n" + LimitLength(e.ToString(), 1000) + "\n```\n";

		body += "<details>\n<summary>Log</summary>\n\n```\n";
		body += LimitLength(ReadAll(), 3000);
		body += "\n```\n</details>";

		var title = message;

		var labels = "bug";

		var url = ApiManager.GetResource(ApiManager.ResourceType.GithubLink);
		url += "/issues/new";
		url += "?body=" + WebUtility.UrlEncode(body);
		url += "&title=" + WebUtility.UrlEncode(title);
		url += "&labels=" + WebUtility.UrlEncode(labels);

		OpenURL(url);
	}

	private static string LimitLength(string input, int length) {
		return input[..Math.Min(length, input.Length)];
	}

	private static void OpenURL(string url) {
		ProcessStartInfo psi = new() {
			FileName = url,
			UseShellExecute = true,
		};
		_ = Process.Start(psi);
	}

	private static string ReadAll() {
		return File.ReadAllText(RatConfig.Paths.LogFile, Encoding.UTF8);
	}
}
