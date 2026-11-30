using System.Diagnostics;
using System.Windows.Input;
using Xunit;

namespace RatScanner.Tests;

public class OverlayHotkeyTests {
	[Fact]
	public void DefaultShortcutsRequireShift() {
		Assert.Equal(new[] { Key.LeftShift, Key.N }, RatConfig.Overlay.Search.Hotkey.KeyboardKeys);
		Assert.Equal(new[] { Key.LeftShift, Key.M }, RatConfig.Hotkeys.OpenMap.KeyboardKeys);
	}

	[Fact]
	public void OnlyTheForegroundGameProcessCanOpenTheOverlay() {
		using var game = Process.GetCurrentProcess();
		var gameProcessId = (uint)game.Id;

		Assert.False(HotkeyManager.CanOpenInteractableOverlay(gameProcessId, []));
		Assert.False(HotkeyManager.CanOpenInteractableOverlay(0, [game]));
		Assert.False(HotkeyManager.CanOpenInteractableOverlay(gameProcessId + 1, [game]));
		Assert.True(HotkeyManager.CanOpenInteractableOverlay(gameProcessId, [game]));
	}
}
