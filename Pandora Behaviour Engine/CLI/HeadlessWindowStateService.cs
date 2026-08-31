// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2023-2026 Pandora Behaviour Engine Contributors

using Pandora.Platform.Windows;

namespace Pandora.CLI;

/// <summary>
/// No-op window service for --headless runs; there is no window to manage.
/// </summary>
public sealed class HeadlessWindowStateService : IWindowStateService
{
	public void Initialize() { }

	public void SetVisualState(WindowVisualState state) { }

	public void FlashWindow() { }

	public void Shutdown() { }
}
