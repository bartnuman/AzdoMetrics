using Avalonia.Threading;
using Serilog.Core;
using Serilog.Events;
using System.Collections.ObjectModel;

namespace AzdoQualityMetrics.Logging;

public sealed class UiLogSink : ILogEventSink
{
    public ObservableCollection<UiLogEntry> Entries { get; } = new();

    public void Emit(LogEvent logEvent)
    {
        var message = logEvent.RenderMessage();
        if (logEvent.Exception is not null)
            message += Environment.NewLine + logEvent.Exception;
        var entry = new UiLogEntry(logEvent.Timestamp.LocalDateTime, logEvent.Level.ToString(), message);
        Dispatcher.UIThread.Post(() =>
        {
            Entries.Add(entry);
            while (Entries.Count > 2000) Entries.RemoveAt(0);
        });
    }
}
