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

    /// <summary>Full path the script for <paramref name="name"/> would be saved at.</summary>
    public static string GetScriptPath(string scriptsDir, string name, ScriptLanguage language)
    {
        var safeName = FileNameSanitizer.MakeSafe(name);
        if (safeName.Length == 0)
            throw new ArgumentException($"'{name}' can't be used as a file name.", nameof(name));

        return Path.Combine(scriptsDir, safeName + Extension(language));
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
