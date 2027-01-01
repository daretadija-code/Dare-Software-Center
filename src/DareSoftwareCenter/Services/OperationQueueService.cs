using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;

namespace DareSoftwareCenter.Services;

public sealed class OperationQueueService
{
    private readonly WinGetService _winGet;
    private readonly DirectManifestFallbackService _fallback;
    private readonly CatalogDatabaseService _catalogDb;
    private readonly WinGetIndexImporter _importer;
    private readonly AppPaths _paths;
    private readonly SettingsService _settings;
    private readonly LoggerService _logger;

    private readonly ConcurrentQueue<TaskQueueItem> _pending = new();
    private readonly SemaphoreSlim _signal = new(0);
    private CancellationTokenSource? _currentTaskCts;
    private TaskQueueItem? _activeTask;

    public ObservableCollection<TaskQueueItem> Tasks { get; } = new();
    public bool IsBusy => _activeTask != null;

    public event Action<TaskQueueItem>? TaskCompleted;
    public event Action<string, bool>? AnnouncementRequested;
    public event Action<string>? OutputLineReceived;
    public event Action? CatalogUpdated;
    public event Action? InstalledStateChanged;

    public OperationQueueService(
        WinGetService winGet,
        DirectManifestFallbackService fallback,
        CatalogDatabaseService catalogDb,
        WinGetIndexImporter importer,
        AppPaths paths,
        SettingsService settings,
        LoggerService logger)
    {
        _winGet = winGet;
        _fallback = fallback;
        _catalogDb = catalogDb;
        _importer = importer;
        _paths = paths;
        _settings = settings;
        _logger = logger;

        _ = Task.Run(ProcessLoopAsync);
    }

    public TaskQueueItem Enqueue(TaskQueueItem item)
    {
        item.State = OperationState.Queued;
        item.StatusMessage = LocalizationService.Instance["TaskState.Queued"];

        RunOnUi(() => Tasks.Insert(0, item));
        _pending.Enqueue(item);
        _signal.Release();

        var msg = LocalizationService.Instance.Format("Msg.TaskQueued", item.KindText, item.TargetName);
        _logger.Info(msg);
        AnnouncementRequested?.Invoke(msg, false);
        return item;
    }

    public void CancelCurrentTask()
    {
        try
        {
            _currentTaskCts?.Cancel();
            if (_activeTask != null)
            {
                _logger.Warn($"Otkazivanje zadatka: {_activeTask.TargetName}");
                EmitOutput($"[OTKAZIVANJE] Zaustavljanje zadatka: {_activeTask.TargetName}...");
            }
        }
        catch { }
    }

    public void ClearFinishedTasks()
    {
        RunOnUi(() =>
        {
            for (int i = Tasks.Count - 1; i >= 0; i--)
            {
                var st = Tasks[i].State;
                if (st is OperationState.Succeeded or OperationState.Failed or OperationState.Cancelled)
                    Tasks.RemoveAt(i);
            }
        });
    }

    private async Task ProcessLoopAsync()
    {
        while (true)
        {
            await _signal.WaitAsync();
            if (!_pending.TryDequeue(out var item))
                continue;

            _activeTask = item;
            _currentTaskCts = new CancellationTokenSource();
            var ct = _currentTaskCts.Token;

            RunOnUi(() =>
            {
                item.StartedAt = DateTime.Now;
                item.State = OperationState.Running;
                item.StatusMessage = LocalizationService.Instance["TaskState.Running"];
            });

            EmitOutput($"================ {item.KindText}: {item.TargetName} ================");

            bool success = false;
            string resultMessage = string.Empty;

            try
            {
                switch (item.Kind)
                {
                    case OperationKind.Install:
                        (success, resultMessage) = await ExecuteInstallAsync(item, ct);
                        if (success)
                        {
                            await Task.Delay(1200, ct);
                            InstalledStateChanged?.Invoke();
                        }
                        break;

                    case OperationKind.Upgrade:
                        (success, resultMessage) = await ExecuteUpgradeAsync(item, ct);
                        if (success)
                        {
                            await Task.Delay(1200, ct);
                            InstalledStateChanged?.Invoke();
                        }
                        break;

                    case OperationKind.Uninstall:
                        (success, resultMessage) = await ExecuteUninstallAsync(item, ct);
                        if (success)
                        {
                            await Task.Delay(1000, ct);
                            InstalledStateChanged?.Invoke();
                        }
                        break;

                    case OperationKind.CatalogRefresh:
                        var (cnt, _) = await _importer.DownloadAndBuildCatalogAsync(
                            _paths.WritableCatalogPath,
                            msg =>
                            {
                                EmitOutput(msg);
                                RunOnUi(() => item.StatusMessage = msg);
                            },
                            ct);
                        _catalogDb.ReloadMetadata();
                        success = cnt > 0;
                        resultMessage = LocalizationService.Instance.Format("Queue.CatalogUpdated", cnt);
                        CatalogUpdated?.Invoke();
                        break;

                    case OperationKind.WinGetInstall:
                        (success, resultMessage) = await _winGet.InstallOrRepairWinGetAsync(
                            msg =>
                            {
                                EmitOutput(msg);
                                RunOnUi(() => item.StatusMessage = msg);
                            },
                            ct);
                        InstalledStateChanged?.Invoke();
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                RunOnUi(() =>
                {
                    item.State = OperationState.Cancelled;
                    item.FinishedAt = DateTime.Now;
                    item.StatusMessage = LocalizationService.Instance["TaskState.Cancelled"];
                });
                EmitOutput($"[OTKAZANO] {item.TargetName}");
                _activeTask = null;
                _currentTaskCts.Dispose();
                _currentTaskCts = null;
                TaskCompleted?.Invoke(item);
                continue;
            }
            catch (Exception ex)
            {
                success = false;
                resultMessage = ex.Message;
                _logger.Error($"Greška pri izvršavanju zadatka {item.TargetName}", ex);
                EmitOutput($"[GREŠKA] {ex.Message}");
            }

            RunOnUi(() =>
            {
                item.FinishedAt = DateTime.Now;
                item.State = success ? OperationState.Succeeded : OperationState.Failed;
                item.StatusMessage = resultMessage;
                item.ProgressPercent = success ? 100 : 0;
            });

            var announce = success
                ? LocalizationService.Instance.Format("Msg.TaskFinishedOk", item.KindText, item.TargetName)
                : LocalizationService.Instance.Format("Msg.TaskFinishedFail", item.KindText, item.TargetName);

            _logger.Info($"{announce} | {resultMessage}");
            EmitOutput($"[{(success ? "USPEŠNO" : "NEUSPEŠNO")}] {resultMessage}");
            AnnouncementRequested?.Invoke(announce, !success);

            _activeTask = null;
            _currentTaskCts.Dispose();
            _currentTaskCts = null;
            TaskCompleted?.Invoke(item);
        }
    }

    private async Task<(bool Success, string Message)> ExecuteInstallAsync(TaskQueueItem item, CancellationToken ct)
    {
        var silent = !item.UseInteractiveInstaller && _settings.Current.SilentInstall;

        // 1. Official Microsoft Office 2021 / 2024 packages via legal Microsoft ODT (no cracks/activators)
        if (MicrosoftOfficeInstallerService.TryGetEdition(item.TargetId, out var officeSpec))
        {
            var officeInstaller = new MicrosoftOfficeInstallerService();
            return await officeInstaller.InstallOfficialEditionAsync(
                officeSpec,
                _paths,
                silent,
                _settings.Current.UseSystemLanguageForInstalledApps,
                line =>
                {
                    EmitOutput(line);
                    RunOnUi(() => item.StatusMessage = line);
                },
                ct);
        }

        // 2. Map Audacity 3.7.9 catalog entry to official WinGet package Audacity.Audacity --version 3.7.9
        var effectiveId = item.TargetId;
        var effectiveVersion = item.TargetVersion;
        if (ProgramAccessibilityService.IsAudacityPrevious379(item.TargetId))
        {
            effectiveId = ProgramAccessibilityService.AudacityLatestId;
            effectiveVersion = ProgramAccessibilityService.AudacityRecommendedVersion;
        }

        if (!_winGet.CurrentStatus.IsAvailable)
            await _winGet.CheckAvailabilityAsync(ct);

        if (_winGet.CurrentStatus.IsAvailable)
        {
            var (ok, _, summary) = await _winGet.InstallPackageAsync(
                effectiveId,
                silent,
                _settings.Current.InstallScope,
                line =>
                {
                    EmitOutput(line);
                    RunOnUi(() => item.StatusMessage = line);
                },
                ct,
                _settings.Current.UseSystemLanguageForInstalledApps,
                effectiveVersion);
            return (ok, summary);
        }

        // Fallback mode without WinGet: official microsoft/winget-pkgs manifest + SHA256 verified installer!
        var pkg = _catalogDb.GetPackageById(effectiveId) ?? new AppPackage
        {
            Id = effectiveId,
            Name = item.TargetName,
            LatestVersion = effectiveVersion ?? string.Empty
        };
        if (!string.IsNullOrWhiteSpace(effectiveVersion))
            pkg.LatestVersion = effectiveVersion;

        return await _fallback.DownloadAndInstallDirectAsync(
            pkg,
            silent,
            line =>
            {
                EmitOutput(line);
                RunOnUi(() => item.StatusMessage = line);
            },
            ct,
            _settings.Current.UseSystemLanguageForInstalledApps);
    }

    private async Task<(bool Success, string Message)> ExecuteUpgradeAsync(TaskQueueItem item, CancellationToken ct)
    {
        var silent = !item.UseInteractiveInstaller && _settings.Current.SilentInstall;

        if (!_winGet.CurrentStatus.IsAvailable)
            await _winGet.CheckAvailabilityAsync(ct);

        if (_winGet.CurrentStatus.IsAvailable)
        {
            if (item.IsTrackedByWinGet)
            {
                var (ok, exitCode, summary) = await _winGet.UpgradePackageAsync(
                    item.TargetId,
                    silent,
                    line =>
                    {
                        EmitOutput(line);
                        RunOnUi(() => item.StatusMessage = line);
                    },
                    ct,
                    _settings.Current.UseSystemLanguageForInstalledApps);

                if (ok || !WinGetService.IsUpgradeNotTrackedByWinGet(exitCode, summary))
                    return (ok, summary);

                EmitOutput("WinGet nije prepoznao staru Registry instalaciju za direktnu nadogradnju — pokretanje zvanične instalacije najnovije verzije preko WinGet-a...");
            }
            else
            {
                EmitOutput($"Program '{item.TargetName}' je prepoznat iz Windows Registry baze — preuzimanje najnovije zvanične verzije ({item.TargetId}) putem WinGet-a...");
            }

            var (instOk, _, instSummary) = await _winGet.InstallPackageAsync(
                item.TargetId,
                silent,
                _settings.Current.InstallScope,
                line =>
                {
                    EmitOutput(line);
                    RunOnUi(() => item.StatusMessage = line);
                },
                ct,
                _settings.Current.UseSystemLanguageForInstalledApps);

            if (instOk)
                return (true, instSummary);

            EmitOutput("WinGet instalacija nije uspela — pokušaj direktnog preuzimanja zvaničnog instalera sa SHA-256 proverom...");
        }

        // Fallback direct installer for newer official catalog version (HTTPS + SHA-256 verified)
        var pkg = _catalogDb.GetPackageById(item.TargetId) ?? new AppPackage
        {
            Id = item.TargetId,
            Name = item.TargetName
        };
        return await _fallback.DownloadAndInstallDirectAsync(
            pkg,
            silent,
            line =>
            {
                EmitOutput(line);
                RunOnUi(() => item.StatusMessage = line);
            },
            ct,
            _settings.Current.UseSystemLanguageForInstalledApps);
    }

    private async Task<(bool Success, string Message)> ExecuteUninstallAsync(TaskQueueItem item, CancellationToken ct)
    {
        var silent = !item.UseInteractiveInstaller && _settings.Current.SilentInstall;

        if (!string.IsNullOrWhiteSpace(item.TargetId) && _winGet.CurrentStatus.IsAvailable)
        {
            var (ok, _, summary) = await _winGet.UninstallPackageAsync(
                item.TargetId,
                silent,
                line =>
                {
                    EmitOutput(line);
                    RunOnUi(() => item.StatusMessage = line);
                },
                ct);

            if (ok) return (true, summary);

            // If WinGet uninstall failed and we have a Registry UninstallString, try it!
            if (!string.IsNullOrWhiteSpace(item.FallbackUninstallCommand))
            {
                EmitOutput("WinGet deinstalacija nije uspela, prelazak na Windows Registry deinstaler...");
                return await _fallback.RunRegistryUninstallAsync(item.FallbackUninstallCommand, EmitOutput, ct);
            }

            return (false, summary);
        }

        if (!string.IsNullOrWhiteSpace(item.FallbackUninstallCommand))
        {
            return await _fallback.RunRegistryUninstallAsync(item.FallbackUninstallCommand, EmitOutput, ct);
        }

        return (false, LocalizationService.Instance["Queue.NoUninstallCommand"]);
    }

    private void EmitOutput(string line)
    {
        _logger.Info(line);
        OutputLineReceived?.Invoke(line);
    }

    private static void RunOnUi(Action action)
    {
        var disp = Application.Current?.Dispatcher;
        if (disp == null || disp.CheckAccess())
            action();
        else
            disp.Invoke(action);
    }
}
