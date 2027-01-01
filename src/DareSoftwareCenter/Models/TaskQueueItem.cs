using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DareSoftwareCenter.Models;

public enum OperationKind
{
    Install,
    Upgrade,
    Uninstall,
    CatalogRefresh,
    WinGetInstall
}

public enum OperationState
{
    Queued,
    Running,
    Succeeded,
    Failed,
    Cancelled
}

public sealed class TaskQueueItem : INotifyPropertyChanged
{
    private OperationState _state = OperationState.Queued;
    private string _statusMessage = string.Empty;
    private int _progressPercent;
    private DateTime? _startedAt;
    private DateTime? _finishedAt;

    public Guid TaskId { get; } = Guid.NewGuid();
    public OperationKind Kind { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public string? TargetVersion { get; set; }
    public string? FallbackUninstallCommand { get; set; }
    public bool UseInteractiveInstaller { get; set; }
    public bool IsTrackedByWinGet { get; set; } = true;
    public DateTime CreatedAt { get; } = DateTime.Now;

    public OperationState State
    {
        get => _state;
        set
        {
            if (_state != value)
            {
                _state = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(AccessibleSummary));
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(AccessibleSummary));
            }
        }
    }

    public int ProgressPercent
    {
        get => _progressPercent;
        set
        {
            if (_progressPercent != value)
            {
                _progressPercent = value;
                OnPropertyChanged();
            }
        }
    }

    public DateTime? StartedAt
    {
        get => _startedAt;
        set { _startedAt = value; OnPropertyChanged(); }
    }

    public DateTime? FinishedAt
    {
        get => _finishedAt;
        set { _finishedAt = value; OnPropertyChanged(); }
    }

    public string KindText
    {
        get
        {
            var loc = Localization.LocalizationService.Instance;
            return Kind switch
            {
                OperationKind.Install => loc["Op.Install"],
                OperationKind.Upgrade => loc["Op.Upgrade"],
                OperationKind.Uninstall => loc["Op.Uninstall"],
                OperationKind.CatalogRefresh => loc["Op.CatalogRefresh"],
                OperationKind.WinGetInstall => loc["Op.WinGetInstall"],
                _ => Kind.ToString()
            };
        }
    }

    public string StateText
    {
        get
        {
            var loc = Localization.LocalizationService.Instance;
            return State switch
            {
                OperationState.Queued => loc["TaskState.Queued"],
                OperationState.Running => loc["TaskState.Running"],
                OperationState.Succeeded => loc["TaskState.Succeeded"],
                OperationState.Failed => loc["TaskState.Failed"],
                OperationState.Cancelled => loc["TaskState.Cancelled"],
                _ => State.ToString()
            };
        }
    }

    public string AccessibleSummary => $"{KindText}: {TargetName}, {StateText}. {StatusMessage}";

    public void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(KindText));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(AccessibleSummary));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
