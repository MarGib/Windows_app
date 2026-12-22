using System;
using System.Collections.Generic;

namespace TidyVault.Models;

public sealed class CleanCategoryItem
{
    public bool IsSelected { get; set; } = true;
    public string Id { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = "Safe"; // Safe, Caution, Admin
    public string Description { get; set; } = string.Empty;
    public List<string> Paths { get; set; } = new();
    public string FilePattern { get; set; } = "*";
    public bool IsRecycleBin { get; set; }
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public double SizeRatio { get; set; } // 0..100 for proportional mini bar
    public string RiskLabel { get; set; } = "Safe";
    public string RiskBgHex => RiskLevel == "Safe" ? "#14382A" : RiskLevel == "Admin" ? "#1E2A4A" : "#3E2D12";
    public string RiskFgHex => RiskLevel == "Safe" ? "#4ADE80" : RiskLevel == "Admin" ? "#818CF8" : "#FBBF24";
    public double SizeMb => TotalBytes / (1024.0 * 1024.0);
    public string SizeDisplay => TotalBytes >= 1024L * 1024 * 1024
        ? $"{TotalBytes / (1024.0 * 1024.0 * 1024.0):0.00} GB"
        : $"{SizeMb:0.0} MB";
}

public sealed class DuplicateFileItem
{
    public bool IsSelected { get; set; }
    public string GroupHash { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FolderPath { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime Modified { get; set; }
    public bool IsOriginal { get; set; }
    public string RoleText { get; set; } = string.Empty;
    public string RoleLabel => !string.IsNullOrEmpty(RoleText) ? RoleText : (IsOriginal ? "Keep (Newest)" : "Duplicate");
    public string RoleBgHex => IsOriginal ? "#14382A" : "#3F1F1D";
    public string RoleFgHex => IsOriginal ? "#4ADE80" : "#FB923C";
    public string SizeDisplay => SizeBytes >= 1024L * 1024
        ? $"{SizeBytes / (1024.0 * 1024.0):0.00} MB"
        : $"{SizeBytes / 1024.0:0.0} KB";
    public string ModifiedText => Modified.ToString("yyyy-MM-dd HH:mm");
}

public sealed class OrganizePlanItem
{
    public bool IsSelected { get; set; } = true;
    public string FileName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string TargetFolderDisplay { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string SizeDisplay => SizeBytes >= 1024L * 1024
        ? $"{SizeBytes / (1024.0 * 1024.0):0.0} MB"
        : $"{SizeBytes / 1024.0:0.0} KB";
}

public sealed class SmartRenameItem
{
    public bool IsSelected { get; set; } = true;
    public string OldName { get; set; } = string.Empty;
    public string SuggestedName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string DirectoryPath { get; set; } = string.Empty;
}

public sealed class BackupFolderOption
{
    public bool IsSelected { get; set; } = true;
    public string Name { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public double SizeRatio { get; set; } // 0..100 for proportional mini bar
    public string SizeDisplay => TotalBytes >= 1024L * 1024 * 1024
        ? $"{TotalBytes / (1024.0 * 1024.0 * 1024.0):0.00} GB"
        : $"{TotalBytes / (1024.0 * 1024.0):0.0} MB";
}
