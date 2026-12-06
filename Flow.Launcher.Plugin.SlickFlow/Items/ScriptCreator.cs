using System.Diagnostics;
using System.IO;
using Flow.Launcher.Plugin.SlickFlow.Utils.Icons;

namespace Flow.Launcher.Plugin.SlickFlow.Items;

/// <summary>Script languages "add &lt;alias&gt; script" can create.</summary>
public enum ScriptLanguage
{
    PowerShell,
    Python,
    JavaScript,
    TypeScript,
    Bash,
    AutoHotkey,
}

/// <summary>
/// Creates new script files in the configured scripts folder and opens them in the
/// configured editor. Backs the "add &lt;aliases&gt; script" flow.
/// </summary>
public static class ScriptCreator
{
    public const string DefaultEditor = "notepad.exe";

    /// <summary>Folder new scripts are saved in. Set from settings.</summary>
    public static string ScriptsDirPath { get; set; } = string.Empty;

    /// <summary>Editor new scripts open in. Empty = Notepad. Set from settings.</summary>
    public static string EditorPath { get; set; } = string.Empty;

    public static IReadOnlyList<ScriptLanguage> Languages { get; } =
        Enum.GetValues<ScriptLanguage>();

    public static string Extension(ScriptLanguage language) => language switch
    {
        ScriptLanguage.PowerShell => ".ps1",
        ScriptLanguage.Python => ".py",
        ScriptLanguage.JavaScript => ".js",
        ScriptLanguage.TypeScript => ".ts",
        ScriptLanguage.Bash => ".sh",
        ScriptLanguage.AutoHotkey => ".ahk",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    public static string DisplayName(ScriptLanguage language) => language switch
    {
        ScriptLanguage.PowerShell => "PowerShell",
        ScriptLanguage.Python => "Python",
        ScriptLanguage.JavaScript => "JavaScript (Node.js)",
        ScriptLanguage.TypeScript => "TypeScript (Node.js)",
        ScriptLanguage.Bash => "Bash",
        ScriptLanguage.AutoHotkey => "AutoHotkey",
        _ => language.ToString(),
    };

    /// <summary>
    /// True when <paramref name="filter"/> is the start of the language's name or its
    /// extension, so "py", "power", "js", "ts", "sh" and "ahk" all work.
    /// </summary>
    public static bool Matches(ScriptLanguage language, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        filter = filter.Trim().TrimStart('.');
        return DisplayName(language).StartsWith(filter, StringComparison.OrdinalIgnoreCase)
            || Extension(language).TrimStart('.').StartsWith(filter, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// What a new script starts with. Bash gets a shebang with a Unix line ending so
    /// editors keep LF endings; bash fails on CRLF. The others start empty.
    /// </summary>
    public static string InitialContent(ScriptLanguage language) =>
        language == ScriptLanguage.Bash ? "#!/usr/bin/env bash\n" : string.Empty;

    /// <summary>The file name (without extension) a script name turns into.</summary>
    /// <param name="BaseName">The cleaned name; empty when <paramref name="Error"/> is set.</param>
    /// <param name="Error">Why no file can be created with this name, or null.</param>
    /// <param name="ChangeNote">What cleaning changed, e.g. "removed / (not allowed in file names)", or null.</param>
    public record ScriptFileName(string BaseName, string? Error, string? ChangeNote)
    {
        public bool IsValid => Error == null;
    }

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// Cleans <paramref name="name"/> into a file name that stays inside the scripts
    /// folder: characters Windows doesn't allow (including / \ and :) are removed and
    /// dots and spaces are trimmed from the ends. Names that end up empty or are
    /// reserved device names (CON, NUL, COM1...) are rejected.
    /// </summary>
    public static ScriptFileName CheckName(string name)
    {
        name ??= string.Empty;
        var safe = FileNameSanitizer.MakeSafe(name);

        if (safe.Length == 0)
            return new ScriptFileName(string.Empty, $"'{name}' has no characters a file name can use.", null);

        // Older Windows treats "con.anything" as the CON device too, so check the part before the first dot.
        var stem = safe.Split('.')[0].Trim();
        if (ReservedNames.Contains(stem))
            return new ScriptFileName(string.Empty, $"'{stem}' is a name Windows reserves for devices.", null);

        string? note = null;
        if (safe != name.Trim())
        {
            var invalid = Path.GetInvalidFileNameChars();
            var removed = name.Where(c => Array.IndexOf(invalid, c) >= 0).Distinct().ToList();
            var parts = new List<string>();
            if (removed.Count > 0)
                parts.Add($"removed {string.Join(" ", removed.Select(Describe))}");

            var withoutInvalid = new string(name.Where(c => Array.IndexOf(invalid, c) < 0).ToArray()).Trim();
            if (withoutInvalid != safe)
                parts.Add("trimmed dots at the ends");

            note = $"{string.Join(", ", parts)} (not allowed in file names)";
        }

        return new ScriptFileName(safe, null, note);
    }

    private static string Describe(char c) => char.IsControl(c) ? $"U+{(int)c:X4}" : c.ToString();

    /// <summary>Full path the script for <paramref name="name"/> would be saved at.</summary>
    /// <exception cref="ArgumentException">The name can't be used as a file name.</exception>
    public static string GetScriptPath(string scriptsDir, string name, ScriptLanguage language)
    {
        var checkedName = CheckName(name);
        if (!checkedName.IsValid)
            throw new ArgumentException(checkedName.Error, nameof(name));

        return Path.Combine(scriptsDir, checkedName.BaseName + Extension(language));
    }

    /// <summary>
    /// Creates an empty script file, or reuses one that already exists (it is never
    /// overwritten). Returns its full path.
    /// </summary>
    public static string CreateScriptFile(string scriptsDir, string name, ScriptLanguage language)
    {
        if (string.IsNullOrWhiteSpace(scriptsDir))
            throw new InvalidOperationException("No scripts folder is configured.");

        Directory.CreateDirectory(scriptsDir);
        var path = GetScriptPath(scriptsDir, name, language);
        if (!File.Exists(path))
            File.WriteAllText(path, InitialContent(language));

        return path;
    }

    /// <summary>Builds the process that opens <paramref name="scriptPath"/> in the editor.</summary>
    public static ProcessStartInfo BuildEditorStartInfo(string? editorPath, string scriptPath)
    {
        var editor = string.IsNullOrWhiteSpace(editorPath) ? DefaultEditor : editorPath.Trim().Trim('"');
        return new ProcessStartInfo
        {
            FileName = editor,
            Arguments = $"\"{scriptPath}\"",
            UseShellExecute = true,
        };
    }

    public static void OpenInEditor(string scriptPath) =>
        Process.Start(BuildEditorStartInfo(EditorPath, scriptPath));
}
