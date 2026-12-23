using Microsoft.Win32;
using SingleInstanceCore;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace RatScanner;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application, ISingleInstance {
	private readonly string[] _webview2RegKeys =
	[
		@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
		@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
		@"HKEY_CURRENT_USER\Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
	];

	protected override void OnStartup(StartupEventArgs e) {
		// Setup single instance mode
		var isFirstInstance = this.InitializeAsFirstInstance(RatConfig.SINGLE_INSTANCE_GUID);
		if (!isFirstInstance) {
			SingleInstance.Cleanup();
			Current.Shutdown(2);
			return;
		}

		SplashScreen? splash = null;
		void ShowSplash() {
			if (splash != null) return;
			splash = new SplashScreen("Resources\\RatLogoMedium.png");
			splash.Show(true, true);
		}
		void CloseSplash() {
			splash?.Close(TimeSpan.Zero);
			splash = null;
		}

		ShowSplash();
		base.OnStartup(e);

		// Set current working directory to executable location
		Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

		// Always registered (not only in Release) so IDE0051 cannot treat the
		// method as unused and delete it, which would break Release builds.
		SetupExceptionHandling();

		// Install webview2 runtime if it is not already
		var existing = _webview2RegKeys.Any(key => Registry.GetValue(key, "pv", null) != null);
		if (!existing) InstallWebview2Runtime();

		RatConfig.LoadConfig();
		Logger.Clear();
		Logger.LogInfo("----- RatScanner " + RatConfig.Version + " -----");

		bool Retry(AggregateException error) {
			Logger.LogWarning("Could not load Tarkov.dev data and no complete offline cache is available.", error);
			CloseSplash();
			return MessageBox.Show(
				"RatScanner couldn't load game data from Tarkov.dev and has no complete offline cache. Check your connection, then select OK to retry or Cancel to close RatScanner.",
				"RatScanner", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;
		}

		// Show the splash again after an update or retry prompt closed it, so a load has visible progress.
		Task Load() {
			ShowSplash();
			return TarkovDevAPI.InitializeCache();
		}

		if (!TryLoadStartupCatalog(() => RatScannerMain.CheckForUpdates(CloseSplash),
			TarkovDevAPI.TryInitializeCacheFromOffline, Load, Retry)) {
			SingleInstance.Cleanup();
			Shutdown(1);
			return;
		}

		// Don't construct the main window (or its data-dependent views) until the catalog is ready.
		StartupUri = new Uri("PageSwitcher.xaml", UriKind.Relative);
	}

	internal static bool TryLoadStartupCatalog(Action checkForUpdates, Func<bool> tryOffline,
		Func<Task> load, Func<AggregateException, bool> shouldRetry) {
		checkForUpdates();
		if (tryOffline()) {
			_ = load();
			return true;
		}

		while (true) {
			try {
				load().Wait();
				return true;
			} catch (AggregateException error) {
				if (!shouldRetry(error.Flatten())) return false;
			}
		}
	}

	public void OnInstanceInvoked(string[] args) {
		Current.Dispatcher.Invoke(() => {
			if (Current.MainWindow == null) return;
			if (args.Length > 1) {
				OnInstanceInvokedWithArgs(args);
				return;
			}

			_ = Current.MainWindow.Activate();
			Current.MainWindow.WindowState = WindowState.Normal;

			// Invert the topmost state twice to bring
			// the window on top but kepe the top most state
			Current.MainWindow.Topmost = !Current.MainWindow.Topmost;
			Current.MainWindow.Topmost = !Current.MainWindow.Topmost;
		});
	}

	public void OnInstanceInvokedWithArgs(string[] args) {
		Action action = args[1] switch {
			"/showUI" => PageSwitcher.Instance.ShowUI,
			"/showMinimalUI" => PageSwitcher.Instance.ShowMinimalUI,
			"/showOverlay" => PageSwitcher.ShowOverlay,
			_ => () => OnInstanceInvoked([]),
		};
		action.Invoke();
	}

	private static void InstallWebview2Runtime() {
		const string installerPath = "MicrosoftEdgeWebview2Setup.exe";

		ProcessStartInfo startInfo = new() {
			CreateNoWindow = false,
			UseShellExecute = false,
			FileName = installerPath,
			WindowStyle = ProcessWindowStyle.Hidden,
			Arguments = "/install"
		};

		try {
			File.WriteAllBytes(installerPath, ApiManager.GetBytes("https://go.microsoft.com/fwlink/p/?LinkId=2124703"));
			using var installer = Process.Start(startInfo) ?? throw new InvalidOperationException("The WebView2 installer did not start.");
			installer.WaitForExit();
		} catch (Exception ex) {
			Logger.LogError("Could not install Webview2", ex);
		}

		try {
			File.Delete(installerPath);
		} catch { }
	}

	private static void SetupExceptionHandling() {
#pragma warning disable IDE0053 // Use expression body for lambda expression
		AppDomain.CurrentDomain.UnhandledException += (s, e) => {
			LogUnhandledException((Exception)e.ExceptionObject, "AppDomain.CurrentDomain.UnhandledException");
		};
#pragma warning restore IDE0053 // Use expression body for lambda expression

		Current.DispatcherUnhandledException += (s, e) => {
			LogUnhandledException(e.Exception, "Application.Current.DispatcherUnhandledException");
			e.Handled = true;
		};

		System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => {
			LogUnhandledException(e.Exception, "TaskScheduler.UnobservedTaskException");
			e.SetObserved();
		};
	}

	private static void LogUnhandledException(Exception exception, string source) {
		exception.Data.Add("Source", source);
		Logger.LogError(exception);
	}
}
