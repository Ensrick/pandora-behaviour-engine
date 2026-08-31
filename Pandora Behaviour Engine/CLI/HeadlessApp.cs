// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2023-2026 Pandora Behaviour Engine Contributors

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pandora.Configuration;
using Pandora.Logging.Extensions;
using Pandora.Logging.NLogger;
using Pandora.Logging.NLogger.UI;
using Pandora.Models.Engine;
using Pandora.Models.Patch.Plugins;
using Pandora.Mods.Abstractions;
using Pandora.Paths.Abstractions;
using Pandora.Platform.Windows;
using Pandora.Settings;

namespace Pandora.CLI;

/// <summary>
/// Console entry point for --headless runs. Builds the same service graph as the
/// GUI, swaps the window service for a no-op, runs the engine once over the active
/// mods, and exits with a non-zero code on failure. No Avalonia lifetime and no
/// window are ever created.
/// </summary>
public static class HeadlessApp
{
	private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

	public static bool ShouldRun(string[] args) =>
		args.Any(arg =>
			arg.Equals("--headless", StringComparison.OrdinalIgnoreCase)
			|| arg.Equals("-hl", StringComparison.OrdinalIgnoreCase)
		);

	public static int Run()
	{
		NativeConsole.TryAttachToParent();

		try
		{
			return RunAsync().GetAwaiter().GetResult();
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"FATAL : {ex}");
			Logger.Fatal(ex, "Headless run failed");
			return 2;
		}
		finally
		{
			NLog.LogManager.Shutdown();
		}
	}

	private static async Task<int> RunAsync()
	{
		var serviceCollection = new ServiceCollection();

		serviceCollection.AddPandoraServices();
		serviceCollection.Replace(
			ServiceDescriptor.Singleton<IWindowStateService, HeadlessWindowStateService>()
		);

		using var services = serviceCollection.BuildServiceProvider();

		var options = services.GetRequiredService<LaunchOptions>();

		var settings = services.GetRequiredService<ISettingsService>();
		settings.Initialize();

		if (options.OutputDirectory is not null)
			settings.Paths.SetOutputFolder(options.OutputDirectory);

		// The NLog internal logger is wired to the console for GUI diagnostics
		// during configuration; in console mode that would drown out engine
		// progress, so mute stdout while the logging pipeline initializes.
		var stdout = Console.Out;
		Console.SetOut(System.IO.TextWriter.Null);
		try
		{
			services.GetRequiredService<LoggingBootstrapper>().Initialize();
			NLog.Common.InternalLogger.LogToConsole = false;
			NLog.Common.InternalLogger.LogLevel = NLog.LogLevel.Off;
		}
		finally
		{
			Console.SetOut(stdout);
		}

		using var consoleLog = services
			.GetRequiredService<ILogEventStream>()
			.Events.Subscribe(evt =>
			{
				if (evt is LogUiEvent.Message message)
					Console.WriteLine(message.Text);
			});

		if (!settings.Paths.IsGameDataValid)
		{
			Logger.UiError($"Game data folder is not valid: {settings.Paths.GameData.FullName}");
			return 1;
		}

		Logger.UiInfo($"Game data folder: {settings.Paths.GameData.FullName}");
		Logger.UiInfo($"Output folder: {settings.Paths.Output.FullName}");

		var applicationPaths = services.GetRequiredService<IApplicationPaths>();
		services
			.GetRequiredService<IPluginManager>()
			.LoadAllPlugins(applicationPaths.AssemblyDirectory);

		var configService = services.GetRequiredService<IEngineConfigurationService>();
		configService.Initialize(options.UseSkyrimDebug64);

		var engine = services.GetRequiredService<IBehaviourEngine>();

		if (options.UseSkyrimDebug64)
			await engine.SwitchConfigurationAsync(configService.CurrentFactory.Create());

		var modService = services.GetRequiredService<IModService>();

		await Task.WhenAll(modService.RefreshModsAsync(), engine.InitializeAsync());

		var activeMods = modService.GetActiveMods();

		var result = await engine.RunAsync(activeMods);

		Logger.UiInfo(result.Message ?? string.Empty);
		Logger.UiInfo($"Launch finished in {result.Duration.TotalSeconds:F2} seconds.");

		await modService.SaveSettingsAsync();

		return result.IsSuccess ? 0 : 1;
	}
}
