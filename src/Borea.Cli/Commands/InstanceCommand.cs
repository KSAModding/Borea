using System.CommandLine;
using System.Globalization;
using Borea.Cli.Output;
using Borea.Core.Game;
using Borea.Core.Index;
using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.ModLoaders;
using Borea.Core.Mods;
using Borea.Core.Planning;

namespace Borea.Cli.Commands;

internal static class InstanceCommand
{
    internal const string InstanceArgumentDescription = "The instance's name, or its id when two names differ only in case.";

    public static Command Build(Func<CancellationToken, Task<CliServices>> services, PassThroughArguments passThrough)
    {
        var instance = new Command("instance", "List, show, create, duplicate, rename, delete, activate, and deactivate instances, set their launch arguments and their mod loader, create one from the mods of the shared profile, export and import modlists, adopt mods that Borea did not install and let Borea take their files over, rename saves and vehicles, and restore or delete their backups.");
        instance.Subcommands.Add(BuildList(services));
        instance.Subcommands.Add(BuildShow(services));
        instance.Subcommands.Add(BuildCreate(services));
        instance.Subcommands.Add(ModListCommands.BuildDuplicate(services));
        instance.Subcommands.Add(ModListCommands.BuildExport(services));
        instance.Subcommands.Add(ModListCommands.BuildImport(services));
        instance.Subcommands.Add(BuildRename(services));
        instance.Subcommands.Add(BuildArguments(services));
        instance.Subcommands.Add(BuildSetArguments(services, passThrough));
        instance.Subcommands.Add(BuildClearArguments(services));
        instance.Subcommands.Add(BuildSetLoader(services));
        instance.Subcommands.Add(BuildDelete(services));
        instance.Subcommands.Add(BuildActivate(services));
        instance.Subcommands.Add(BuildDeactivate(services));
        instance.Subcommands.Add(BuildMods(services));
        instance.Subcommands.Add(BuildScan(services));
        instance.Subcommands.Add(BuildAdopt(services));
        instance.Subcommands.Add(BuildTakeOwnership(services));
        instance.Subcommands.Add(BuildImportProfile(services));
        instance.Subcommands.Add(GameSaveCommands.BuildRenameSave(services));
        instance.Subcommands.Add(GameSaveCommands.BuildRenameVehicle(services));
        instance.Subcommands.Add(BackupCommands.BuildList(services));
        instance.Subcommands.Add(BackupCommands.BuildRestore(services));
        instance.Subcommands.Add(BackupCommands.BuildDelete(services));
        return instance;
    }

    private static Command BuildList(Func<CancellationToken, Task<CliServices>> services)
    {
        var json = ArgumentRules.Json();
        var list = new Command("list", "Print every instance and mark the active one.");
        list.Options.Add(json);

        list.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, ct) =>
        {
            var activeId = await cli.Instances.GetActiveInstanceIdAsync().ConfigureAwait(false);
            var instances = (await cli.Instances.GetAllAsync().ConfigureAwait(false))
                .OrderBy(instance => instance.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(instance => instance.CreatedAt)
                .ToList();
            var views = new List<InstanceView>();
            foreach (var instance in instances)
                views.Add(InstanceView.From(instance, instance.InstanceId == activeId, await LastPlayedAsync(cli, instance, ct).ConfigureAwait(false)));

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, views);
                return ExitCodes.Done;
            }

            if (views.Count == 0)
            {
                output.WriteLine("No instances.");
                return ExitCodes.Done;
            }

            var nameWidth = views.Max(view => view.Name.Length);
            var sourceWidth = instances.Max(instance => Describe(instance.Source).Length);
            foreach (var (instance, view) in instances.Zip(views))
            {
                var marker = view.Active ? "*" : " ";
                output.WriteLine($"{marker} {view.Name.PadRight(nameWidth)}  {view.Id}  {Describe(instance.Source).PadRight(sourceWidth)}  {DescribeLastPlayed(view.LastPlayedAt)}");
            }

            return ExitCodes.Done;
        }));

        return list;
    }

    private static Command BuildShow(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var json = ArgumentRules.Json();
        var show = new Command("show", "Print one instance, the game build it runs on, the mod loader its mods need and the one it starts, when it was last played, and how long it was played.");
        show.Arguments.Add(instance);
        show.Options.Add(json);

        show.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var activeId = await cli.Instances.GetActiveInstanceIdAsync().ConfigureAwait(false);
            var lastPlayedAt = await LastPlayedAsync(cli, target, ct).ConfigureAwait(false);
            var playtime = await cli.Playtime.GetPlaytimeAsync(target.InstanceId, ct).ConfigureAwait(false);
            var loaderNeed = LoaderNeed.For(target);
            var game = cli.InstanceGames.Resolve(target);
            var installed = await cli.LoaderVersions.ListAsync(ct).ConfigureAwait(false);
            var resolution = await ResolveLoaderOrWarnAsync(cli, target, installed, error, ct).ConfigureAwait(false);
            var content = new List<InstalledContentView>();
            foreach (var record in await cli.InstalledContent.ListAsync(target.InstanceId, ct).ConfigureAwait(false))
                content.Add(InstalledContentView.From(record, await cli.InstalledContent.CompareAsync(target.InstanceId, record, ct).ConfigureAwait(false)));
            var view = InstanceDetailsView.From(target, target.InstanceId == activeId, lastPlayedAt, playtime, loaderNeed, installed, resolution, game) with
            {
                Vehicles = content.Where(item => item.Type == ContentType.Vehicle).ToList(),
                Saves = content.Where(item => item.Type == ContentType.Save).ToList(),
            };

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, view);
                return ExitCodes.Done;
            }

            output.WriteLine($"{view.Name} ({view.Id})");
            output.WriteLine($"Active: {(view.Active ? "yes" : "no")}");
            output.WriteLine($"Source: {Describe(target.Source)}");
            output.WriteLine($"Created: {Timestamp(view.CreatedAt)}");
            output.WriteLine($"Game build: {DescribeGameBuild(cli, game)}");
            output.WriteLine($"Mods: {view.ModCount}");
            output.WriteLine($"Mod loader: {DescribeLoaderNeed(view.ModLoaders)}");
            output.WriteLine($"Mod loader setting: {DescribeLoaderSetting(view.Loader, resolution?.Version)}");
            output.WriteLine($"Launch arguments: {DescribeLaunchArguments(target)}");
            output.WriteLine($"Last played: {(view.LastPlayedAt is { } lastPlayed ? Timestamp(lastPlayed) : "never")}");
            output.WriteLine($"Playtime: {DescribePlaytime(playtime)}");
            output.WriteLine($"Sessions: {playtime.Sessions}");
            foreach (var (label, items) in new[] { ("Vehicles", view.Vehicles), ("Saves", view.Saves) })
            {
                if (items.Count == 0)
                    continue;

                output.WriteLine($"{label} Borea installed:");
                foreach (var item in items)
                    output.WriteLine($"  {item.Id} {item.Version}  {item.Folder}{(item.Changed ? "  changed" : string.Empty)}");
            }

            return ExitCodes.Done;
        }));

        return show;
    }

    /// <summary>
    /// The loader version that a launch of <paramref name="instance"/> would start, or null with a warning when the
    /// listings cannot be read, so that the rest of the instance is still printed.
    /// </summary>
    private static async Task<InstanceLoaderResolution?> ResolveLoaderOrWarnAsync(CliServices cli, Instance instance, IReadOnlyList<InstalledLoaderVersion> installed, TextWriter error, CancellationToken cancellationToken)
    {
        try
        {
            var game = cli.InstanceGames.Resolve(instance);
            return await LoaderLookup.ResolveAsync(cli, instance, installed, game.Version?.Version, givenLoaderId: null, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or HttpRequestException)
        {
            error.WriteLine($"warning: Borea could not read the mod loader listings, so it cannot say which loader version '{instance.Name}' starts. {exception.Message}");
            return null;
        }
    }

    /// <summary>"MyLoader automatic (starts 0.4.8)", "MyLoader pinned at 0.4.7 (not installed)" and the cases between them.</summary>
    private static string DescribeLoaderSetting(InstanceLoaderView loader, LoaderVersionResolution? resolved)
    {
        var name = loader.Id is null ? "" : $"{loader.Id} ";
        if (loader.PinnedVersion is { } pin)
            return $"{name}pinned at {pin} ({(loader.Installed ? "installed" : "not installed")})";

        var state = loader switch
        {
            { Id: null } => "no mod loader is chosen",
            { Installed: true, Version: { } version } => $"starts {version}",
            { Installed: true } => "starts the installed copy, version unknown",
            { Version: { } version } => $"needs {version}, not installed",
            _ when resolved?.Problem == LoaderVersionProblem.NoRelease => "not installed, and no release fits the game and the mods",
            _ => "not installed",
        };
        return $"{name}automatic ({state})";
    }

    private static async Task<DateTimeOffset?> LastPlayedAsync(CliServices cli, Instance instance, CancellationToken cancellationToken)
        => instance.LastPlayedWith(await cli.GameLog.GetLastWriteAsync(instance.InstanceId, cancellationToken).ConfigureAwait(false));

    private static string DescribeLastPlayed(DateTimeOffset? lastPlayed)
        => lastPlayed is { } at ? $"last played {Timestamp(at)}" : "never played";

    /// <summary>"none needed", or each loader with its range, installed version and the mods that need it.</summary>
    private static string DescribeLoaderNeed(IReadOnlyList<ModLoaderNeedView> loaders)
    {
        if (loaders.Count == 0)
            return "none needed by the mods, the instance still starts through an installed loader that takes an instance";

        var described = loaders.Select(loader =>
        {
            // the combined bounds of a conflict hold no version, so each mod's own bounds are named instead
            if (loader.Conflict)
            {
                var asks = loader.Requirements.Select(requirement => $"{requirement.ModId} needs {Bounds(requirement.MinVersion, requirement.MaxVersion)}");
                return $"{loader.Id}, the mods need versions that do not overlap: {string.Join(", ", asks)}";
            }

            var state = loader.InstalledVersion is { } installed
                ? loader.Accepted == true ? $"{installed} installed" : $"{installed} installed, outside the range"
                : loader.Installed ? "installed, version unknown" : "not installed";
            return $"{loader.Id} {Bounds(loader.MinVersion, loader.MaxVersion)}, {state}, needed by {string.Join(", ", loader.NeededBy)}";
        });
        var text = string.Join("; ", described);
        return loaders.Count > 1 ? $"{text} (one launch can only start one of them)" : text;

        static string Bounds(string min, string? max) => max is null ? $"{min} or newer" : $"{min} to {max}";
    }

    private static string DescribeGameBuild(CliServices cli, InstanceGame game)
    {
        if (game.KeptBuild is not { } build)
        {
            return game.Version is { } installed
                ? $"from the game folder of the settings ({installed.Version?.ToString() ?? installed.RawVersion})"
                : "from the game folder of the settings, version unknown";
        }

        return game.Problem == KeptBuildProblem.None
            ? $"{build}, kept for this instance"
            : $"{build}, kept for this instance, but {InstanceLookup.DescribeKeptBuildProblem(cli, game)}";
    }

    private static string DescribePlaytime(InstancePlaytime playtime)
    {
        if (!playtime.IsKnown)
            return "unknown, the newest game log could not be read";

        var total = playtime.Total.TotalHours >= 1
            ? $"{(int)playtime.Total.TotalHours} h {playtime.Total.Minutes} min"
            : $"{(int)playtime.Total.TotalMinutes} min";
        return playtime.IncludesRunningSession ? $"{total}, including the current session" : total;
    }

    private static string Timestamp(DateTimeOffset at) => at.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string DescribeLaunchArguments(Instance instance)
        => instance.LaunchArguments.Count == 0 ? "none" : ArgumentLine.Join(instance.LaunchArguments);

    private static Command BuildCreate(Func<CancellationToken, Task<CliServices>> services)
    {
        var name = ArgumentRules.Text("name", "The display name. Names compare case-insensitively.");
        var json = ArgumentRules.Json();
        var create = new Command("create", "Create an empty instance with a copy of the game's settings.toml and HUD layouts.");
        create.Arguments.Add(name);
        create.Options.Add(json);

        create.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, _) =>
        {
            var created = await cli.Instances.CreateAsync(parseResult.GetRequiredValue(name), InstanceSource.Custom.Value).ConfigureAwait(false);
            WarnSettingsNotCopied(error, created.SettingsError);

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, new CreateView(created.Instance.InstanceId, created.Instance.Name, created.Activated));
                return ExitCodes.Done;
            }

            output.WriteLine(DescribeCreated(created));
            return ExitCodes.Done;
        }));

        return create;
    }

    internal static string DescribeCreated(InstanceCreateResult created)
        => $"Created instance '{created.Instance.Name}' ({created.Instance.InstanceId}).{NowActive(created.Activated)}";

    /// <summary>
    /// Says on the error stream that a new instance came without a copy of its settings, when <paramref name="settingsError"/> says why.
    /// The source can be the game or, for a duplicate, the source instance, so the text does not name it.
    /// </summary>
    internal static void WarnSettingsNotCopied(TextWriter error, string? settingsError)
    {
        if (settingsError is not null)
            error.WriteLine($"warning: Borea could not copy all settings and HUD layouts into the new instance, so the game uses its defaults for what is missing. {settingsError}");
    }

    private static string NowActive(bool activated) => activated ? " It is now the active instance." : string.Empty;

    private static Command BuildRename(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var newName = ArgumentRules.Text("new-name", "The new display name.");
        var rename = new Command("rename", "Give an instance a new name.");
        rename.Arguments.Add(instance);
        rename.Arguments.Add(newName);

        rename.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, _) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var renamed = parseResult.GetRequiredValue(newName);
            await cli.Instances.RenameAsync(target.InstanceId, renamed).ConfigureAwait(false);

            output.WriteLine($"Renamed '{target.Name}' to '{renamed}'.");
            return ExitCodes.Done;
        }));

        return rename;
    }

    private static Command BuildArguments(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var json = ArgumentRules.Json();
        var arguments = new Command("arguments", "Print the launch arguments that every launch of an instance passes to the loader and the game.");
        arguments.Arguments.Add(instance);
        arguments.Options.Add(json);

        arguments.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, _) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            if (parseResult.GetValue(json))
                JsonOutput.Write(output, LaunchArgumentsView.From(target));
            else
                output.WriteLine(target.LaunchArguments.Count == 0 ? $"No launch arguments for '{target.Name}'." : ArgumentLine.Join(target.LaunchArguments));

            return ExitCodes.Done;
        }));

        return arguments;
    }

    private static Command BuildSetArguments(Func<CancellationToken, Task<CliServices>> services, PassThroughArguments passThrough)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var json = ArgumentRules.Json();
        var set = new Command("set-arguments", "Save the arguments after -- as the launch arguments of an instance, in place of the saved ones.");
        set.Arguments.Add(instance);
        set.Options.Add(json);
        passThrough.Accept(set);

        set.SetAction((parseResult, cancellationToken) =>
        {
            if (passThrough.Values.Count == 0)
            {
                parseResult.InvocationConfiguration.Error.WriteLine("Put the launch arguments after --, for example 'borea instance set-arguments <instance> -- -Name value'. To remove them, use 'borea instance clear-arguments <instance>'.");
                return Task.FromResult(ExitCodes.Usage);
            }

            return CommandRunner.RunAsync(parseResult, passThrough, services, cancellationToken, async (cli, output, error, ct) =>
            {
                var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
                await RefuseHandoverFlagAsync(cli, passThrough.Values, error, ct).ConfigureAwait(false);
                var saved = await SaveLaunchArgumentsAsync(cli, target, passThrough.Values, ct).ConfigureAwait(false);

                if (parseResult.GetValue(json))
                    JsonOutput.Write(output, LaunchArgumentsView.From(saved));
                else
                    output.WriteLine($"Saved the launch arguments of '{saved.Name}': {ArgumentLine.Join(saved.LaunchArguments)}");

                return ExitCodes.Done;
            });
        });

        return set;
    }

    private static Command BuildClearArguments(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var json = ArgumentRules.Json();
        var clear = new Command("clear-arguments", "Remove the launch arguments of an instance.");
        clear.Arguments.Add(instance);
        clear.Options.Add(json);

        clear.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var saved = await SaveLaunchArgumentsAsync(cli, target, [], ct).ConfigureAwait(false);

            if (parseResult.GetValue(json))
                JsonOutput.Write(output, LaunchArgumentsView.From(saved));
            else
                output.WriteLine($"Removed the launch arguments of '{saved.Name}'.");

            return ExitCodes.Done;
        }));

        return clear;
    }

    private static Command BuildSetLoader(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var loaderId = ArgumentRules.Text("loader-id", "The mod loader that the instance starts, or 'auto' to let Borea choose the loader and its version.");
        var version = new Option<string?>("--version")
        {
            Description = "The exact release that the instance keeps, also when a newer one fits. 'auto', or no --version, lets Borea choose the newest release that fits the game and the mods.",
        };
        var json = ArgumentRules.Json();
        var set = new Command(
            "set-loader",
            "Set the mod loader that an instance starts and its version. The instance keeps a pinned version, also when the game changes, until it is set to 'auto' again.");
        set.Arguments.Add(instance);
        set.Arguments.Add(loaderId);
        set.Options.Add(version);
        set.Options.Add(json);
        set.Validators.Add(result =>
        {
            if (IsAuto(result.GetValue(loaderId)) && result.GetValue(version) is { } given && !IsAuto(given))
                result.AddError("'auto' lets Borea choose the loader and its version. To pin a version, name the loader, for example 'borea instance set-loader <instance> StarMap --version 0.4.7'.");
        });

        set.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var setting = await LoaderSettingAsync(cli, parseResult.GetRequiredValue(loaderId), parseResult.GetValue(version), ct).ConfigureAwait(false);
            var saved = await cli.Instances.UpdateAsync(target.InstanceId, record =>
            {
                record.SetLoader(setting);
                return record;
            }, ct).ConfigureAwait(false);

            // the pin is kept also when it is not installed, because the player can install it after this
            if (setting is { LoaderId: { } id, Version: { } pin }
                && InstalledLoaderVersion.Find(await cli.LoaderVersions.ListAsync(ct).ConfigureAwait(false), id, pin) is null)
            {
                error.WriteLine($"warning: {id} {pin} is not installed, so '{saved.Name}' cannot start until it is. Install it with 'borea loader install {id} --version {pin}'.");
            }

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, new SetLoaderView(saved.InstanceId, saved.Name, LoaderSettingView.From(setting)));
                return ExitCodes.Done;
            }

            output.WriteLine(setting switch
            {
                { LoaderId: null } => $"'{saved.Name}' starts the mod loader and the version that Borea chooses.",
                { Version: null } => $"'{saved.Name}' starts the newest {setting.LoaderId} release that fits the game and the mods.",
                _ => $"'{saved.Name}' starts {setting.LoaderId} {setting.Version}.",
            });
            return ExitCodes.Done;
        }));

        return set;
    }

    /// <summary>
    /// The setting that the arguments of <c>set-loader</c> ask for. A loader id must name a mod loader listing, and the
    /// setting keeps the id as the listing spells it.
    /// </summary>
    private static async Task<LoaderSetting> LoaderSettingAsync(CliServices cli, string loaderId, string? version, CancellationToken cancellationToken)
    {
        if (IsAuto(loaderId))
            return LoaderSetting.Automatic;

        ModVersion? pin = null;
        if (version is not null && !IsAuto(version))
        {
            if (!ModVersion.TryParse(version, out var parsed))
                throw new InvalidOperationException($"'{version}' is not a version. Give a release such as 0.4.7, or 'auto'.");

            pin = parsed;
        }

        var listing = await LoaderLookup.GetListingAsync(cli.Mods, loaderId, cancellationToken).ConfigureAwait(false);
        return pin is { } exact ? LoaderSetting.Pinned(listing.ModId, exact) : LoaderSetting.ForLoader(listing.ModId);
    }

    private static bool IsAuto(string? value) => string.Equals(value, "auto", StringComparison.OrdinalIgnoreCase);

    private static Task<Instance> SaveLaunchArgumentsAsync(CliServices cli, Instance target, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        => cli.Instances.UpdateAsync(target.InstanceId, saved =>
        {
            saved.SetLaunchArguments(arguments);
            return saved;
        }, cancellationToken);

    /// <summary>
    /// Refuses an argument that the listing of an installed mod loader reads as
    /// its instance flag, from the cached index. The launch checks the listing
    /// it uses again, so a listing that cannot be read now only gives a warning.
    /// </summary>
    private static async Task RefuseHandoverFlagAsync(CliServices cli, IReadOnlyList<string> arguments, TextWriter error, CancellationToken cancellationToken)
    {
        // the listing names one flag for every version of a loader, so a loader with several versions is read once
        var installed = await cli.LoaderVersions.ListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var loaderId in installed.Select(version => version.LoaderId).Distinct(ModIds.Comparer))
        {
            ModMetadata? listing;
            try
            {
                listing = await cli.ReadOnlyMods.GetListingAsync(loaderId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                error.WriteLine($"warning: The listing of {loaderId} could not be read, so Borea checks the arguments when the instance launches. {exception.Message}");
                continue;
            }

            if (listing is { Type: ContentType.ModLoader, Provides.Instance: { } handover } && handover.FlagIn(arguments) is { } flag)
                throw new InvalidOperationException($"{listing.Name} takes the instance folder after '{flag}', and Borea passes that on every launch. A second one could make {listing.Name} use another folder, so the launch arguments were not saved.");
        }
    }

    private static Command BuildDelete(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var delete = new Command("delete", "Delete an instance, everything in its folder, and the backups of its saves and vehicles.");
        delete.Arguments.Add(instance);

        delete.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, _) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            await cli.Instances.DeleteAsync(target.InstanceId).ConfigureAwait(false);

            output.WriteLine($"Deleted instance '{target.Name}' ({target.InstanceId}).");
            return ExitCodes.Done;
        }));

        return delete;
    }

    private static Command BuildActivate(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var activate = new Command("activate", "Make an instance the active one. It is the instance that launches, and the one 'enable' and 'disable' act on when --instance is absent.");
        activate.Arguments.Add(instance);

        activate.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, _) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            await cli.Instances.SetActiveInstanceAsync(target.InstanceId).ConfigureAwait(false);

            output.WriteLine($"Active instance: '{target.Name}' ({target.InstanceId}).");
            return ExitCodes.Done;
        }));

        return activate;
    }

    private static Command BuildDeactivate(Func<CancellationToken, Task<CliServices>> services)
    {
        var json = ArgumentRules.Json();
        var deactivate = new Command("deactivate", "Leave no instance active. Borea deletes nothing, and 'enable' and 'disable' then need --instance.");
        deactivate.Options.Add(json);

        deactivate.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, _) =>
        {
            var activeId = await cli.Instances.GetActiveInstanceIdAsync().ConfigureAwait(false);
            var previous = activeId is { } id ? await cli.Instances.GetByIdAsync(id).ConfigureAwait(false) : null;
            await cli.Instances.ClearActiveInstanceAsync().ConfigureAwait(false);

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, new DeactivateView(activeId is not null, activeId, previous?.Name));
                return ExitCodes.Done;
            }

            output.WriteLine(activeId switch
            {
                null => "No instance was active.",
                _ when previous is not null => $"No instance is active now. '{previous.Name}' ({activeId}) was the active instance.",
                _ => $"No instance is active now. The active instance was {activeId}, which does not exist any more.",
            });
            return ExitCodes.Done;
        }));

        return deactivate;
    }

    private static Command BuildMods(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var json = ArgumentRules.Json();
        var mods = new Command("mods", "Print the manifest entries in load order.");
        mods.Arguments.Add(instance);
        mods.Options.Add(json);

        mods.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, _, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var entries = await cli.ModState.GetEntriesAsync(target.InstanceId, ct).ConfigureAwait(false);

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, entries.Select(entry => new ModView(entry.ModId, entry.Enabled)));
                return ExitCodes.Done;
            }

            if (entries.Count == 0)
            {
                output.WriteLine($"No mods in '{target.Name}'.");
                return ExitCodes.Done;
            }

            foreach (var entry in entries)
                output.WriteLine($"{(entry.Enabled ? "enabled " : "disabled")}  {entry.ModId}");

            return ExitCodes.Done;
        }));

        return mods;
    }

    private static Command BuildScan(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var json = ArgumentRules.Json();
        var scan = new Command("scan", "Print the mod folders that Borea did not install, and the recorded mods whose folder is gone.");
        scan.Arguments.Add(instance);
        scan.Options.Add(json);

        scan.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var foreignMods = await cli.ForeignModAdopter.ScanAsync(target.InstanceId, ct).ConfigureAwait(false);
            var missingIds = await cli.MissingMods.ScanAsync(target.InstanceId, ct).ConfigureAwait(false);
            var snapshot = foreignMods.Count > 0 || missingIds.Count > 0 ? await ReadIndexOrWarnAsync(cli, error, ct).ConfigureAwait(false) : null;
            var views = foreignMods.Select(mod => ForeignModView.From(mod, snapshot)).ToList();
            var missing = missingIds
                .Select(id => target.Mods.First(mod => ModIds.Equals(mod.ModId, id)))
                .Select(mod => new MissingModView(mod.ModId, mod.Version.ToString(), IsListedMod(snapshot, mod.ModId)))
                .ToList();

            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, new ScanView(views, missing));
                return ExitCodes.Done;
            }

            if (views.Count == 0)
            {
                output.WriteLine($"No mod folders in '{target.Name}' that Borea did not install.");
            }
            else
            {
                var folderWidth = views.Max(view => view.Folder.Length);
                foreach (var view in views)
                {
                    output.WriteLine($"{view.Folder.PadRight(folderWidth)}  {DescribeIndexState(view.InIndex)}");
                    if (view.DependencyReadError is not null)
                        error.WriteLine($"warning: The mod.toml of '{view.Folder}' could not be read. {view.DependencyReadError}");
                }
            }

            if (missing.Count == 0)
            {
                output.WriteLine($"Every mod recorded in '{target.Name}' is on disk.");
                return ExitCodes.Done;
            }

            output.WriteLine($"{ModCount(missing.Count)} recorded in '{target.Name}' but not on disk:");
            var idWidth = missing.Max(view => view.Id.Length);
            foreach (var view in missing)
                output.WriteLine($"{view.Id.PadRight(idWidth)}  {view.Version}  {DescribeIndexState(view.InIndex)}");

            return ExitCodes.Done;
        }));

        return scan;
    }

    private static Command BuildAdopt(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var folder = ArgumentRules.Text("folder", "The name of the mod folder in the instance.");
        folder.Validators.Add(result =>
        {
            var value = result.GetValueOrDefault<string>();
            if (value is "." or ".."
                || value.Contains(Path.DirectorySeparatorChar)
                || value.Contains(Path.AltDirectorySeparatorChar))
                result.AddError($"'{value}' is not a folder name.");
        });
        var archive = new Option<string>("--archive")
        {
            Description = "The archive the folder was installed from. Its SHA-256 must match a release in the content index.",
            Required = true,
        };
        archive.Validators.Add(result =>
        {
            if (string.IsNullOrWhiteSpace(result.GetValueOrDefault<string>()))
                result.AddError("The --archive value cannot be empty.");
        });
        var adopt = new Command("adopt", "Record a mod folder that Borea did not install as the index release its archive matches. Borea does not delete or change the folder.");
        adopt.Arguments.Add(instance);
        adopt.Arguments.Add(folder);
        adopt.Options.Add(archive);

        adopt.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var folderName = parseResult.GetRequiredValue(folder);
            var result = await cli.ForeignModAdopter
                .AdoptArchiveAsync(target.InstanceId, folderName, Path.GetFullPath(parseResult.GetRequiredValue(archive)), ct)
                .ConfigureAwait(false);

            if (result.InstalledMod is not { } adopted)
            {
                error.WriteLine($"error: The archive (SHA-256 {result.Sha256}) matches no release of '{folderName}' in the content index. The folder stays as it is.");
                return ExitCodes.Failed;
            }

            output.WriteLine($"Adopted '{adopted.ModId}' {adopted.Version} in '{target.Name}'.");
            return ExitCodes.Done;
        }));

        return adopt;
    }

    private static Command BuildTakeOwnership(Func<CancellationToken, Task<CliServices>> services)
    {
        var instance = ArgumentRules.Text("instance", InstanceArgumentDescription);
        var mod = ArgumentRules.Text("mod-id", "The id of a mod in the instance that Borea did not install.");
        var withDependencies = new Option<bool>("--with-dependencies") { Description = "Also install the required dependencies of the release that the instance does not have." };
        var withoutDependencies = new Option<bool>("--without-dependencies") { Description = "Take the mod over although required dependencies of the release are missing." };
        var takeOwnership = new Command(
            "take-ownership",
            "Install the release a mod is recorded as over its folder, so Borea owns its files and can update and remove it. The mod keeps its place in the instance and its enabled state, and files in the folder that the release does not hold are lost. A required dependency that the instance does not have stops the command, unless --with-dependencies or --without-dependencies says what to do.");
        takeOwnership.Arguments.Add(instance);
        takeOwnership.Arguments.Add(mod);
        takeOwnership.Options.Add(withDependencies);
        takeOwnership.Options.Add(withoutDependencies);
        takeOwnership.Validators.Add(result =>
        {
            if (result.GetValue(withDependencies) && result.GetValue(withoutDependencies))
                result.AddError("Pass --with-dependencies or --without-dependencies, not both.");
        });

        takeOwnership.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, ct) =>
        {
            var target = await InstanceLookup.ResolveAsync(cli.Instances, parseResult.GetRequiredValue(instance)).ConfigureAwait(false);
            var modId = parseResult.GetRequiredValue(mod);

            // a mod that is not foreign goes on to the handover, which says why it refuses
            if (target.Mods.FirstOrDefault(item => ModIds.Equals(item.ModId, modId)) is { Ownership: ModInstallOwnership.Foreign } recorded)
            {
                var dependencies = HandoverDependencies.Check(target, recorded);
                foreach (var dependency in dependencies.NotInstalled)
                    output.WriteLine($"note: {dependency} is not installed. Borea does not install it.");

                if (dependencies.Missing.Count > 0)
                {
                    if (parseResult.GetValue(withDependencies))
                    {
                        dependencies = await dependencies.PlanAsync(
                            cli.InstallPlanner,
                            target,
                            recorded,
                            cli.Mods,
                            InstanceLookup.GameVersionOf(cli, target),
                            cli.GamePlatform.Current,
                            ct).ConfigureAwait(false);
                        ModInstallCommands.PrintPlan(output, dependencies.Plan!);
                        if (dependencies.NotOwned.Count > 0)
                        {
                            throw new InvalidOperationException(
                                $"Borea does not manage {string.Join(", ", dependencies.NotOwned.Select(id => $"'{id}'"))} yet, so it cannot update it. " +
                                "Take it over first with 'borea instance take-ownership', or run the command with --without-dependencies.");
                        }

                        if (!dependencies.CanInstallMissing)
                            throw new InvalidOperationException("Borea cannot install the missing dependencies. Run the command with --without-dependencies to take the mod over without them.");

                        await ModInstallCommands.ExecuteAsync(cli, dependencies.Plan!, error, ct).ConfigureAwait(false);
                    }
                    else if (parseResult.GetValue(withoutDependencies))
                    {
                        foreach (var dependency in dependencies.Missing)
                            error.WriteLine($"warning: {dependency} is not installed.");
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            $"'{recorded.ModId}' {recorded.Version} needs what '{target.Name}' does not have: {string.Join("; ", dependencies.Missing)}. " +
                            "Run the command with --with-dependencies to install it as well, or with --without-dependencies to take the mod over without it.");
                    }
                }
            }

            var result = await cli.ForeignModHandover
                .TakeOwnershipAsync(target.InstanceId, modId, new InstallProgressOutput(error), ct)
                .ConfigureAwait(false);

            var owned = result.Installed;
            output.WriteLine($"Borea manages '{owned.ModId}' {owned.Version} in '{target.Name}' now.");
            if (result.RetainedRecoveryDirectory is { } kept)
                error.WriteLine($"warning: Borea could not delete the previous files of '{owned.ModId}'. They stay in {kept}.");

            return ExitCodes.Done;
        }));

        return takeOwnership;
    }

    private static Command BuildImportProfile(Func<CancellationToken, Task<CliServices>> services)
    {
        var name = ArgumentRules.Text("name", "The display name of the new instance. Names compare case-insensitively.");
        var dryRun = new Option<bool>("--dry-run") { Description = "Print the mods the import would copy, and change nothing." };
        var json = ArgumentRules.Json();
        var import = new Command(
            "import-profile",
            "Create an instance from copies of the mods in the shared profile in My Games/Kitten Space Agency, with the same load order and enabled state. A copy whose files match an index release is recorded as that release, and every other copy is a manual install. The shared profile stays as it is.");
        import.Arguments.Add(name);
        import.Options.Add(dryRun);
        import.Options.Add(json);

        import.SetAction((parseResult, cancellationToken) => CommandRunner.RunAsync(parseResult, services, cancellationToken, async (cli, output, error, ct) =>
        {
            var instanceName = parseResult.GetRequiredValue(name);
            if (parseResult.GetValue(dryRun))
                return await PreviewImportAsync(cli, instanceName, parseResult.GetValue(json), output, error, ct).ConfigureAwait(false);

            var result = await cli.SharedProfileImporter.ImportAsync(instanceName, ct).ConfigureAwait(false);
            WarnSettingsNotCopied(error, result.SettingsError);
            var views = result.Mods.Select(ImportedModView.From).ToList();
            if (parseResult.GetValue(json))
            {
                JsonOutput.Write(output, new ImportView(result.Instance.InstanceId, result.Instance.Name, result.Activated, views));
            }
            else
            {
                output.WriteLine($"Created instance '{result.Instance.Name}' ({result.Instance.InstanceId}) with {ModCount(views.Count)} from the shared profile.{NowActive(result.Activated)}");
                var folderWidth = views.Max(view => view.Folder.Length);
                foreach (var view in views)
                    output.WriteLine($"{(view.Enabled ? "enabled " : "disabled")}  {view.Folder.PadRight(folderWidth)}  {(view.Version is null ? "manual install" : $"release {view.Version}")}");
            }

            foreach (var mod in result.Mods.Where(mod => !mod.HasManifestEntry))
                error.WriteLine($"warning: '{mod.FolderName}' is not a valid content id, so Borea wrote no manifest entry for it. The game adds it disabled on its next start.");

            foreach (var failed in result.Mods.Where(mod => mod.MatchError is not null).GroupBy(mod => mod.MatchError))
            {
                var folders = failed.Select(mod => $"'{mod.FolderName}'").ToList();
                var outcome = folders.Count == 1 ? "it stays a manual install" : "they stay manual installs";
                error.WriteLine($"warning: Borea could not check {string.Join(", ", folders)} against the content index, so {outcome}. {failed.Key}");
            }

            return ExitCodes.Done;
        }));

        return import;
    }

    private static async Task<int> PreviewImportAsync(CliServices cli, string instanceName, bool json, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        var mods = await cli.SharedProfileImporter.GetModsAsync(cancellationToken).ConfigureAwait(false);
        if (mods.Count == 0)
            throw new InvalidOperationException("The shared profile has no mods to import.");

        await InstanceLookup.RequireFreeNameAsync(cli.Instances, instanceName).ConfigureAwait(false);

        var snapshot = await ReadIndexOrWarnAsync(cli, error, cancellationToken).ConfigureAwait(false);
        var views = mods.Select(mod => new ProfileModView(mod.FolderName, mod.Enabled, IsListedMod(snapshot, mod.FolderName))).ToList();
        if (json)
        {
            JsonOutput.Write(output, new ImportPreviewView(instanceName, views));
            return ExitCodes.Done;
        }

        output.WriteLine($"Would create instance '{instanceName}' with {ModCount(views.Count)} from the shared profile. Nothing was changed.");
        var folderWidth = views.Max(view => view.Folder.Length);
        foreach (var view in views)
            output.WriteLine($"{(view.Enabled ? "enabled " : "disabled")}  {view.Folder.PadRight(folderWidth)}  {DescribeIndexState(view.InIndex)}");

        return ExitCodes.Done;
    }

    private static async Task<ContentIndexSnapshot?> ReadIndexOrWarnAsync(CliServices cli, TextWriter error, CancellationToken cancellationToken)
    {
        try
        {
            return await cli.IndexSnapshots.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or FormatException)
        {
            error.WriteLine($"warning: The content index could not be read. {exception.Message}");
            return null;
        }
    }

    private static string DescribeIndexState(bool? inIndex) => inIndex switch
    {
        true => "in the content index",
        false => "not in the content index",
        null => "content index not available",
    };

    private static string ModCount(int count) => count == 1 ? "1 mod" : $"{count} mods";

    private static bool? IsListedMod(ContentIndexSnapshot? snapshot, string folderName)
        => snapshot?.Listings.Any(listing => ModIds.Equals(listing.Id, folderName) && listing.Authored?.Type == ContentType.Mod);

    private static string Describe(InstanceSource source) => source switch
    {
        InstanceSource.FromModPack pack => $"modpack {pack.ModPackId} {pack.Version}",
        _ => "custom",
    };

    /// <summary>One entry of <c>instance list --json</c>.</summary>
    private sealed record InstanceView(Guid Id, string Name, bool Active, InstanceSourceView Source, DateTimeOffset CreatedAt, DateTimeOffset? LastPlayedAt)
    {
        public static InstanceView From(Instance instance, bool active, DateTimeOffset? lastPlayedAt)
            => new(instance.InstanceId, instance.Name, active, InstanceSourceView.From(instance.Source), instance.CreatedAt, lastPlayedAt);
    }

    /// <summary><c>instance show --json</c>.</summary>
    private sealed record InstanceDetailsView(Guid Id, string Name, bool Active, InstanceSourceView Source, DateTimeOffset CreatedAt, int ModCount, IReadOnlyList<ModLoaderNeedView> ModLoaders, InstanceLoaderView Loader, IReadOnlyList<string> LaunchArguments, DateTimeOffset? LastPlayedAt, PlaytimeView Playtime, GameBuildView GameBuild)
    {
        public static InstanceDetailsView From(Instance instance, bool active, DateTimeOffset? lastPlayedAt, InstancePlaytime playtime, LoaderNeed need, IReadOnlyList<InstalledLoaderVersion> installed, InstanceLoaderResolution? resolution, InstanceGame game)
            => new(
                instance.InstanceId,
                instance.Name,
                active,
                InstanceSourceView.From(instance.Source),
                instance.CreatedAt,
                instance.Mods.Count,
                need.Loaders.Select(loader => ModLoaderNeedView.From(loader, installed, resolution)).ToList(),
                InstanceLoaderView.From(instance.Loader, resolution),
                instance.LaunchArguments,
                lastPlayedAt,
                PlaytimeView.From(playtime),
                GameBuildView.From(game));

        /// <summary>The vehicles Borea installed, with whether the player changed them since.</summary>
        public IReadOnlyList<InstalledContentView> Vehicles { get; init; } = [];

        public IReadOnlyList<InstalledContentView> Saves { get; init; } = [];
    }

    /// <summary>One vehicle or save Borea installed, for <c>instance show</c>.</summary>
    private sealed record InstalledContentView(string Id, string Version, string Folder, bool Changed)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public ContentType Type { get; init; }

        public static InstalledContentView From(InstalledContentRecord record, InstalledContentChanges changes) =>
            new(record.ListingId, record.Version.ToString(), record.FolderName, !changes.IsUnchanged) { Type = record.Type };
    }

    /// <summary>One loader the mods of an instance need, for <c>instance show</c>.</summary>
    private sealed record ModLoaderNeedView(string Id, string MinVersion, string? MaxVersion, bool Conflict, IReadOnlyList<string> NeededBy, IReadOnlyList<ModLoaderBoundsView> Requirements, bool Installed, string? InstalledVersion, bool? Accepted)
    {
        /// <summary>
        /// The installed state is of the version that the instance starts when <paramref name="resolution"/> chose this loader,
        /// else of the recorded version, or of the newest one when no version of this loader is recorded.
        /// </summary>
        public static ModLoaderNeedView From(NeededLoader loader, IReadOnlyList<InstalledLoaderVersion> installed, InstanceLoaderResolution? resolution)
        {
            var versions = InstalledLoaderVersion.Of(installed, loader.LoaderId);
            var start = resolution?.Version is { } resolved && ModIds.Equals(resolved.LoaderId, loader.LoaderId)
                ? resolution.Start
                : versions.FirstOrDefault(version => version.IsRecorded) ?? versions.FirstOrDefault();
            var version = start?.Version;
            return new(
                loader.LoaderId,
                loader.MinVersion.ToString(),
                loader.MaxVersion?.ToString(),
                loader.HasConflict,
                loader.NeededBy,
                loader.Requirements.Select(requirement => new ModLoaderBoundsView(requirement.ModId, requirement.MinVersion.ToString(), requirement.MaxVersion?.ToString())).ToList(),
                start is not null,
                version?.ToString(),
                version is { } known ? loader.Accepts(known) : null);
        }
    }

    /// <summary>
    /// The mod loader setting of an instance and what it starts, for <c>instance show</c>. The version is the one that starts,
    /// else the one to install, and the id is null when no loader can be chosen.
    /// </summary>
    private sealed record InstanceLoaderView(string? Id, string Mode, string? PinnedVersion, string? Version, bool Installed)
    {
        public static InstanceLoaderView From(LoaderSetting setting, InstanceLoaderResolution? resolution)
        {
            var start = resolution?.Start;
            var version = start is not null ? start.Version : resolution?.Version?.Missing?.Version ?? setting.Version;
            return new(resolution?.Version?.LoaderId ?? setting.LoaderId, LoaderMode(setting), setting.Version?.ToString(), version?.ToString(), start is not null);
        }
    }

    /// <summary>The JSON shape of <c>instance set-loader</c>.</summary>
    private sealed record SetLoaderView(Guid Id, string Name, LoaderSettingView Loader);

    private sealed record LoaderSettingView(string? Id, string Mode, string? PinnedVersion)
    {
        public static LoaderSettingView From(LoaderSetting setting) => new(setting.LoaderId, LoaderMode(setting), setting.Version?.ToString());
    }

    private static string LoaderMode(LoaderSetting setting) => setting.IsPinned ? "pinned" : "automatic";

    /// <summary>The JSON shape of <c>instance arguments</c>, <c>set-arguments</c> and <c>clear-arguments</c>.</summary>
    private sealed record LaunchArgumentsView(Guid Id, string Name, IReadOnlyList<string> Arguments)
    {
        public static LaunchArgumentsView From(Instance instance) => new(instance.InstanceId, instance.Name, instance.LaunchArguments);
    }

    private sealed record PlaytimeView(long TotalSeconds, int Sessions, bool IncludesRunningSession, int UnreadableLogs, bool Known)
    {
        public static PlaytimeView From(InstancePlaytime playtime)
            => new((long)playtime.Total.TotalSeconds, playtime.Sessions, playtime.IncludesRunningSession, playtime.UnreadableLogs, playtime.IsKnown);
    }

    /// <summary>
    /// The build an instance runs. <see cref="Kept"/> is null when it runs on the game folder of the settings, and
    /// <see cref="Version"/> is null when that version is unknown or the kept build has a problem.
    /// </summary>
    private sealed record GameBuildView(string? Kept, string? Version, string Problem)
    {
        public static GameBuildView From(InstanceGame game)
            => new(
                game.KeptBuild?.ToString(),
                game.Version?.Version?.ToString(),
                game.Problem switch
                {
                    KeptBuildProblem.None => "none",
                    KeptBuildProblem.Missing => "missing",
                    KeptBuildProblem.WrongVersion => "wrong-version",
                    _ => "unknown",
                });
    }

    /// <summary>What one mod asks of the loader, so a script sees which mod asks for which end of a conflict.</summary>
    private sealed record ModLoaderBoundsView(string ModId, string MinVersion, string? MaxVersion);

    private sealed record InstanceSourceView(string Kind, string? ModPackId, string? Version)
    {
        public static InstanceSourceView From(InstanceSource source) => source switch
        {
            InstanceSource.FromModPack pack => new("modpack", pack.ModPackId, pack.Version.ToString()),
            _ => new("custom", null, null),
        };
    }

    private sealed record CreateView(Guid Id, string Name, bool Activated);

    /// <summary>The JSON shape of <c>instance deactivate</c>. The id and name are of the instance that was active, and null when none was.</summary>
    private sealed record DeactivateView(bool Deactivated, Guid? Id, string? Name);

    private sealed record ModView(string Id, bool Enabled);

    /// <summary>The JSON shape of <c>instance scan</c>, one list per direction.</summary>
    private sealed record ScanView(IReadOnlyList<ForeignModView> ForeignFolders, IReadOnlyList<MissingModView> MissingMods);

    /// <summary>One recorded mod of <c>instance scan --json</c> whose folder is gone.</summary>
    private sealed record MissingModView(string Id, string Version, bool? InIndex);

    /// <summary>One folder of <c>instance scan --json</c> that Borea did not install.</summary>
    private sealed record ForeignModView(string Folder, bool? InIndex, IReadOnlyList<DependencyView> Dependencies, string? DependencyReadError)
    {
        public static ForeignModView From(ForeignMod mod, ContentIndexSnapshot? snapshot)
            => new(
                mod.FolderName,
                IsListedMod(snapshot, mod.FolderName),
                mod.Dependencies.Select(dependency => new DependencyView(dependency.ModId, dependency.Optional)).ToList(),
                mod.DependencyReadError);
    }

    private sealed record DependencyView(string Id, bool Optional);

    /// <summary>The JSON shape of <c>instance import-profile --dry-run</c>.</summary>
    private sealed record ImportPreviewView(string Name, IReadOnlyList<ProfileModView> Mods);

    private sealed record ProfileModView(string Folder, bool Enabled, bool? InIndex);

    /// <summary>The JSON shape of <c>instance import-profile</c>. A copy without a version is a manual install.</summary>
    private sealed record ImportView(Guid Id, string Name, bool Activated, IReadOnlyList<ImportedModView> Mods);

    private sealed record ImportedModView(string Folder, bool Enabled, bool ManifestEntry, string? Version, string? MatchError)
    {
        public static ImportedModView From(SharedProfileImportedMod mod)
            => new(mod.FolderName, mod.Enabled, mod.HasManifestEntry, mod.Release?.Version.ToString(), mod.MatchError);
    }
}
