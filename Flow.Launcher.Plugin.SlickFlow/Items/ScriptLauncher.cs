using System.IO;

namespace Flow.Launcher.Plugin.SlickFlow.Items;

/// <summary>
/// Rewrites script targets (.ps1, .py, .pyw, .js/.mjs/.cjs, .ts/.mts/.cts, .sh/.bash, .ahk)
/// into an interpreter invocation so they
/// run instead of opening in whatever editor the file association points at.
/// </summary>
public static class ScriptLauncher
{
    /// <summary>
    /// Python installation configured in settings. May be a python.exe path or the
    /// installation folder. When empty, an interpreter is detected on PATH.
    /// </summary>
    public static string PythonPath { get; set; } = string.Empty;

    /// <summary>
    /// Run .ps1 scripts with PowerShell 7 (pwsh.exe) instead of Windows PowerShell.
    /// Falls back to powershell.exe when pwsh isn't installed.
    /// </summary>
    public static bool UsePwsh { get; set; }

    /// <summary>
    /// Node.js installation configured in settings. May be a node.exe path or the
    /// installation folder. When empty, node.exe is detected on PATH.
    /// </summary>
    public static string NodePath { get; set; } = string.Empty;

    /// <summary>
    /// bash.exe (or its folder) for .sh/.bash scripts. When empty, Git Bash is detected.
    /// </summary>
    public static string BashPath { get; set; } = string.Empty;

    /// <summary>
    /// AutoHotkey executable (or its folder) for .ahk scripts. When empty, .ahk files
    /// open through their Windows file association, which lets AutoHotkey's own
    /// launcher pick v1 or v2 for each script.
    /// </summary>
    public static string AutoHotkeyPath { get; set; } = string.Empty;

    public record LaunchTarget(string FileName, string Arguments, bool IsScript);

    public static LaunchTarget Resolve(string fileName, string arguments) =>
        Resolve(fileName, arguments, PythonPath, UsePwsh,
            nodePath: NodePath, bashPath: BashPath, autoHotkeyPath: AutoHotkeyPath);

    /// <param name="findExecutable">
    /// Locates an executable by file name, returning its full path or null.
    /// Defaults to a PATH search; injectable for tests.
    /// </param>
    public static LaunchTarget Resolve(
        string fileName,
        string arguments,
        string? pythonPath,
        bool usePwsh = false,
        Func<string, string?>? findExecutable = null,
        string? nodePath = null,
        string? bashPath = null,
        string? autoHotkeyPath = null)
    {
        findExecutable ??= FindExecutable;
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        switch (extension)
        {
            case ".ps1":
                return new LaunchTarget(
                    ResolvePowerShell(usePwsh, findExecutable),
                    Join($"-NoProfile -ExecutionPolicy Bypass -File {Quote(fileName)}", arguments),
                    true);

            case ".py":
            case ".pyw":
                var interpreter = ResolvePythonExecutable(pythonPath, windowless: extension == ".pyw")
                    ?? DetectPython(windowless: extension == ".pyw", findExecutable);
                if (interpreter == null)
                    return new LaunchTarget(fileName, arguments, false);

                return new LaunchTarget(interpreter, Join(Quote(fileName), arguments), true);

            // Without this, Windows opens .js with Windows Script Host (JScript).
            case ".js":
            case ".mjs":
            case ".cjs":
            // Node 22.18+ runs TypeScript directly by stripping type annotations.
            case ".ts":
            case ".mts":
            case ".cts":
                var node = ResolveNodeExecutable(nodePath) ?? findExecutable("node.exe");
                if (node == null)
                    return new LaunchTarget(fileName, arguments, false);

                return new LaunchTarget(node, Join(Quote(fileName), arguments), true);

            case ".sh":
            case ".bash":
                var bash = ResolveConfiguredExecutable(bashPath, "bash.exe") ?? findExecutable("bash.exe");
                if (bash == null)
                    return new LaunchTarget(fileName, arguments, false);

                // Git Bash understands C:/... paths; forward slashes avoid backslash escaping.
                return new LaunchTarget(bash, Join(Quote(fileName.Trim('"').Replace('\\', '/')), arguments), true);

            case ".ahk":
                var ahk = ResolveConfiguredExecutable(
                    autoHotkeyPath, "AutoHotkey64.exe", "AutoHotkey.exe", "AutoHotkey32.exe", "AutoHotkeyU64.exe");
                if (ahk == null)
                    return new LaunchTarget(fileName, arguments, false);

                return new LaunchTarget(ahk, Join(Quote(fileName), arguments), true);

            default:
                return new LaunchTarget(fileName, arguments, false);
        }
    }

    /// <summary>
    /// Returns node.exe for the configured installation, or null when nothing
    /// usable is configured.
    /// </summary>
    public static string? ResolveNodeExecutable(string? nodePath) =>
        ResolveConfiguredExecutable(nodePath, "node.exe");

    /// <summary>
    /// Resolves a configured interpreter setting: either an executable path, or a folder
    /// containing one of <paramref name="exeNames"/> (checked in order). Returns null
    /// when the setting is empty or points at nothing usable.
    /// </summary>
    public static string? ResolveConfiguredExecutable(string? configured, params string[] exeNames)
    {
        if (string.IsNullOrWhiteSpace(configured))
            return null;

        var path = configured.Trim().Trim('"');
        if (Directory.Exists(path))
        {
            foreach (var exeName in exeNames)
            {
                var candidate = Path.Combine(path, exeName);
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        return File.Exists(path) ? path : null;
    }

    public static string ResolvePowerShell(bool usePwsh, Func<string, string?>? findExecutable = null)
    {
        findExecutable ??= FindExecutable;
        if (usePwsh)
        {
            var pwsh = findExecutable("pwsh.exe");
            if (pwsh != null)
                return pwsh;
        }

        return "powershell.exe";
    }

    /// <summary>
    /// Returns the interpreter executable for the configured installation, or null
    /// when nothing usable is configured.
    /// </summary>
    public static string? ResolvePythonExecutable(string? pythonPath, bool windowless = false)
    {
        if (string.IsNullOrWhiteSpace(pythonPath))
            return null;

        var path = pythonPath.Trim().Trim('"');
        var exeName = windowless ? "pythonw.exe" : "python.exe";

        if (Directory.Exists(path))
        {
            var candidate = Path.Combine(path, exeName);
            if (File.Exists(candidate))
                return candidate;

            // Fall back to python.exe when the installation has no pythonw.exe.
            candidate = Path.Combine(path, "python.exe");
            return File.Exists(candidate) ? candidate : null;
        }

        if (!File.Exists(path))
            return null;

        // An explicit python.exe was chosen; prefer its sibling pythonw.exe for .pyw.
        if (windowless)
        {
            var sibling = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, "pythonw.exe");
            if (File.Exists(sibling))
                return sibling;
        }

        return path;
    }

    /// <summary>
    /// Finds an installed interpreter when none is configured. Prefers the official
    /// py launcher (it picks the newest installed Python), then python on PATH.
    /// </summary>
    public static string? DetectPython(bool windowless, Func<string, string?>? findExecutable = null)
    {
        findExecutable ??= FindExecutable;

        var candidates = windowless
            ? new[] { "pyw.exe", "py.exe", "pythonw.exe", "python.exe" }
            : new[] { "py.exe", "python.exe" };

        foreach (var candidate in candidates)
        {
            var found = findExecutable(candidate);
            if (found != null)
                return found;
        }

        return null;
    }

    /// <summary>
    /// Searches PATH plus well-known install locations for <paramref name="exeName"/>.
    /// Skips the WindowsApps folder: its python.exe is a Store stub that opens the
    /// Microsoft Store instead of running anything when Python isn't installed.
    /// </summary>
    public static string? FindExecutable(string exeName)
    {
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Concat(WellKnownDirectories());

        foreach (var dir in dirs)
        {
            var trimmed = dir.Trim().Trim('"');
            if (trimmed.Length == 0 || trimmed.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
                continue;

            // System32\bash.exe is the WSL launcher, which can't run a Windows script path.
            if (IsWslBash(exeName, trimmed))
                continue;

            try
            {
                var candidate = Path.Combine(trimmed, exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (ArgumentException)
            {
                // Malformed PATH entry - ignore it.
            }
        }

        return null;
    }

    private static IEnumerable<string> WellKnownDirectories()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        yield return Path.Combine(programFiles, "PowerShell", "7");
        yield return Path.Combine(localAppData, "Programs", "Python", "Launcher");
        yield return Path.Combine(programFiles, "nodejs");
        yield return Path.Combine(programFiles, "Git", "bin");
        yield return Path.Combine(localAppData, "Programs", "Git", "bin");
    }

    private static bool IsWslBash(string exeName, string dir) =>
        exeName.Equals("bash.exe", StringComparison.OrdinalIgnoreCase) &&
        (dir.TrimEnd('\\', '/').EndsWith(@"\System32", StringComparison.OrdinalIgnoreCase) ||
         dir.TrimEnd('\\', '/').EndsWith(@"\Sysnative", StringComparison.OrdinalIgnoreCase));

    private static string Quote(string path) => $"\"{path.Trim('"')}\"";

    private static string Join(string head, string tail) =>
        string.IsNullOrWhiteSpace(tail) ? head : $"{head} {tail}";
}
