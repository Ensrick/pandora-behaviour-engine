// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2023-2026 Pandora Behaviour Engine Contributors

using System.Runtime.InteropServices;

namespace Pandora.CLI;

/// <summary>
/// Attaches the process to the parent console so a WinExe build can still write
/// to stdout/stderr when launched from a terminal. A failed attach (no parent
/// console, or the streams are already redirected) is harmless and ignored.
/// </summary>
internal static class NativeConsole
{
	private const int ATTACH_PARENT_PROCESS = -1;

	[DllImport("kernel32.dll", ExactSpelling = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool AttachConsole(int dwProcessId);

	public static void TryAttachToParent()
	{
		if (!System.OperatingSystem.IsWindows())
			return;

		_ = AttachConsole(ATTACH_PARENT_PROCESS);
	}
}
