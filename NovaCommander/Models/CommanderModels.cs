using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;

namespace NovaCommander.Models;

public sealed class FileEntryItem : INotifyPropertyChanged
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public bool IsParentEntry { get; set; }
    public bool IsRemote { get; set; }
    public DateTime Modified { get; set; }
    public string AttributesText { get; set; } = string.Empty;
    public string CompareTag { get; set; } = string.Empty; // "", "unique", "newer", "older", "diff"

    private long _sizeBytes;
    public long SizeBytes
    {
        get => _sizeBytes;
        set { _sizeBytes = value; OnPropertyChanged(); OnPropertyChanged(nameof(SizeDisplay)); }
    }

    private double _sizeRatio;
    public double SizeRatio
    {
        get => _sizeRatio;
        set { _sizeRatio = value; OnPropertyChanged(); }
    }

    public string IconGlyph
    {
        get
        {
            if (IsParentEntry) return "↩";
            if (IsDirectory) return IsRemote ? "🌐" : "📁";
            return Extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".webp" or ".ico" or ".tif" or ".tiff" => "🖼",
                ".pdf" => "📕",
                ".doc" or ".docx" or ".odt" or ".rtf" => "📘",
                ".xls" or ".xlsx" or ".csv" => "📊",
                ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "📦",
                ".mp3" or ".flac" or ".wav" or ".ogg" or ".m4a" => "🎵",
                ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" => "🎬",
                ".exe" or ".msi" or ".bat" or ".cmd" or ".ps1" => "⚙",
                ".cs" or ".py" or ".js" or ".ts" or ".json" or ".xml" or ".html" or ".css" or ".md" or ".txt" or ".ini" or ".log" => "📝",
                _ => "📄"
            };
        }
    }

    public string SizeDisplay
    {
        get
        {
            if (IsParentEntry) return "";
            if (IsDirectory && SizeBytes <= 0) return "<DIR>";
            return FormatBytes(SizeBytes);
        }
    }

    public string ModifiedDisplay => IsParentEntry ? "" : Modified == DateTime.MinValue ? "—" : Modified.ToString("yyyy-MM-dd HH:mm");

    public string RowBadgeBg => CompareTag switch
    {
        "unique" => "#1E3A5F",
        "newer" => "#14382A",
        "diff" => "#3E2D12",
        _ => "Transparent"
    };

    public static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes} B";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? prop = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public sealed class RemoteSite
{
    public string Name { get; set; } = string.Empty;
    public string Protocol { get; set; } = "FTP"; // FTP, FTPS, SFTP
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 21;
    public string Username { get; set; } = string.Empty;
    public string RemotePath { get; set; } = "/";
    public bool PassiveMode { get; set; } = true;
}

public sealed class TransferJob : INotifyPropertyChanged
{
    public string Id { get; } = Guid.NewGuid().ToString("N").Substring(0, 8);
    public string Operation { get; set; } = "Copy"; // Copy, Move, Delete, Upload, Download
    public string Title { get; set; } = string.Empty;
    public CancellationTokenSource Cts { get; } = new();

    private double _percent;
    public double Percent { get => _percent; set { _percent = value; OnPropertyChanged(); OnPropertyChanged(nameof(StatusLine)); } }

    private string _speedText = "0 MB/s";
    public string SpeedText { get => _speedText; set { _speedText = value; OnPropertyChanged(); OnPropertyChanged(nameof(StatusLine)); } }

    private string _detailText = "Waiting...";
    public string DetailText { get => _detailText; set { _detailText = value; OnPropertyChanged(); OnPropertyChanged(nameof(StatusLine)); } }

    private bool _isDone;
    public bool IsDone { get => _isDone; set { _isDone = value; OnPropertyChanged(); } }

    private bool _isFailed;
    public bool IsFailed { get => _isFailed; set { _isFailed = value; OnPropertyChanged(); } }

    public string StatusLine => $"{Percent:0}%  •  {SpeedText}  •  {DetailText}";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? prop = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public sealed class PanelTabState
{
    public string Path { get; set; } = string.Empty;
    public System.Collections.Generic.Stack<string> BackStack { get; } = new();
    public System.Collections.Generic.Stack<string> ForwardStack { get; } = new();
    public string Label => string.IsNullOrWhiteSpace(Path)
        ? "Home"
        : System.IO.Path.GetFileName(Path.TrimEnd('\\', '/')) is string n && n.Length > 0
            ? n
            : Path;
    public RemoteSite? RemoteSite { get; set; }
    public string? SessionPassword { get; set; }
    public bool IsRemote => RemoteSite != null;
}
