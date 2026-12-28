using System.IO;
using System.Text;

namespace DareSoftwareCenter.Services;

public sealed class LoggerService
{
    private readonly object _sync = new();
    private readonly AppPaths _paths;
    private readonly StringBuilder _sessionLog = new();

    public event Action<string>? LogLineAdded;

    public string CurrentLogFile => Path.Combine(_paths.LogsDirectory, $"dsc_{DateTime.Now:yyyyMMdd}.log");

    public LoggerService(AppPaths paths)
    {
        _paths = paths;
    }

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message, Exception? ex = null)
        => Write("ERROR", ex == null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}");

    public string GetSessionLog()
    {
        lock (_sync)
            return _sessionLog.ToString();
    }

    private void Write(string level, string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}";
        lock (_sync)
        {
            _sessionLog.AppendLine(line);
            if (_sessionLog.Length > 250_000)
            {
                _sessionLog.Remove(0, _sessionLog.Length - 180_000);
            }

            try
            {
                File.AppendAllText(CurrentLogFile, line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Ignore disk log failure so app never crashes
            }
        }

        LogLineAdded?.Invoke(line);
    }
}
