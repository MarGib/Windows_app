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
    public string TagColor { get; set; } = string.Empty; // "", "Red", "Orange", "Green", "Blue", "Purple"
    public string TagDot => string.IsNullOrEmpty(TagColor) ? "" : "●";
    public string TagDotBrushHex => TagColor switch
    {
        "Red" => "#EF4444",
        "Orange" => "#F59E0B",
        "Green" => "#22C55E",
        "Blue" => "#38BDF8",
        "Purple" => "#A855F7",
        _ => "Transparent"
    };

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

    public string FileKind
    {
        get
        {
            if (IsParentEntry) return "parent";
            if (IsDirectory) return IsRemote ? "remote" : "dir";
            string e = (Extension ?? "").TrimStart('.').ToLowerInvariant();
            return e switch
            {
                "exe" or "msi" or "bat" or "cmd" or "ps1" or "com" or "scr" or "vbs" => "exe",
                "jpg" or "jpeg" or "png" or "bmp" or "gif" or "webp" or "ico" or "svg" or "tif" or "tiff" or "heic" => "img",
                "pdf" => "pdf",
                "doc" or "docx" or "odt" or "rtf" or "epub" => "doc",
                "xls" or "xlsx" or "csv" or "ods" or "ppt" or "pptx" => "sheet",
                "zip" or "rar" or "7z" or "tar" or "gz" or "bz2" or "xz" or "iso" or "dmg" => "zip",
                "mp3" or "flac" or "wav" or "ogg" or "m4a" or "aac" or "wma" => "audio",
                "mp4" or "mkv" or "avi" or "mov" or "webm" or "wmv" or "m4v" => "video",
                "cs" or "py" or "js" or "ts" or "jsx" or "tsx" or "json" or "xml" or "html" or "css" or "sql" or "yml" or "yaml" or "cpp" or "h" or "java" or "go" or "rs" => "code",
                "txt" or "md" or "ini" or "log" or "cfg" or "conf" or "env" => "text",
                "lnk" or "url" => "lnk",
                _ => "other"
            };
        }
    }

    public string IconGlyph => FileKind switch
    {
        "parent" => "↩",
        "remote" => "FTP",
        "dir" => "DIR",
        "exe" => "EXE",
        "img" => "IMG",
        "pdf" => "PDF",
        "doc" => "DOC",
        "sheet" => "XLS",
        "zip" => "ZIP",
        "audio" => "AUD",
        "video" => "VID",
        "code" => "COD",
        "text" => "TXT",
        "lnk" => "LNK",
        _ => "•"
    };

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
    public ManualResetEventSlim PauseEvent { get; } = new(true);

    private bool _isPaused;
    public bool IsPaused { get => _isPaused; set { _isPaused = value; if (value) PauseEvent.Reset(); else PauseEvent.Set(); OnPropertyChanged(); OnPropertyChanged(nameof(PauseGlyph)); OnPropertyChanged(nameof(StatusLine)); } }
    public string PauseGlyph => IsPaused ? "▶" : "⏸";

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
