using System.IO;
using Flow.Launcher.Plugin.SlickFlow.Items;
using Flow.Launcher.Plugin.SlickFlow.Items.Abstract;
using Flow.Launcher.Plugin.SlickFlow.items;

namespace Flow.Launcher.Plugin.SlickFlow.Commands.CommandHandlers;

public class AddCommandHandler : ICommandHandler
{
    /// <summary>Second argument that switches "add" into the create-a-script flow.</summary>
    public const string ScriptKeyword = "script";

    private readonly IItemRepository _itemRepo;
    private readonly ItemValidator _itemValidator;
    private readonly string _slickFlowIcon;
    private readonly IPublicAPI? _api;
    private readonly Func<string> _scriptsDir;
    private readonly Action<string> _openEditor;

    /// <param name="itemRepo">Where new items are stored.</param>
    /// <param name="itemValidator">Checks aliases aren't already taken.</param>
    /// <param name="slickFlowIcon">Icon shown on the command's results.</param>
    /// <param name="api">Flow's API, used to rewrite the query bar; null in tests.</param>
    /// <param name="scriptsDir">Where new scripts go; defaults to <see cref="ScriptCreator.ScriptsDirPath"/>.</param>
    /// <param name="openEditor">Opens a new script; defaults to <see cref="ScriptCreator.OpenInEditor"/>.</param>
    public AddCommandHandler(
        IItemRepository itemRepo,
        ItemValidator itemValidator,
        string slickFlowIcon,
        IPublicAPI? api = null,
        Func<string>? scriptsDir = null,
        Action<string>? openEditor = null)
    {
        _itemRepo = itemRepo;
        _itemValidator = itemValidator;
        _slickFlowIcon = slickFlowIcon;
        _api = api;
        _scriptsDir = scriptsDir ?? (() => ScriptCreator.ScriptsDirPath);
        _openEditor = openEditor ?? ScriptCreator.OpenInEditor;
    }

    public List<Result> Handle(string[] args)
    {
        args = args.Where(a => !string.IsNullOrWhiteSpace(a)).ToArray();
        var results = new List<Result>();

        if (args.Length == 0)
        {
            results.Add(UsageResult());
            return results;
        }

        var aliases = ParseAliases(args[0]);

        if (args.Length == 1)
            return CreateScriptOptionResults(args[0], aliases);

        if (args[1].Equals(ScriptKeyword, StringComparison.OrdinalIgnoreCase) && args.Length <= 3)
            return ScriptLanguageResults(args[0], aliases, args.Length == 3 ? args[2] : string.Empty);

        // File or URL (remove quotes only if they exist)
        var fileOrUrl = args[1].Trim();
        if ((fileOrUrl.StartsWith('"') && fileOrUrl.EndsWith('"')) ||
            (fileOrUrl.StartsWith('\'') && fileOrUrl.EndsWith('\'')))
        {
            fileOrUrl = fileOrUrl.Substring(1, fileOrUrl.Length - 2);
        }

        string fileArgs = string.Empty;
        int runAs = 0;

        if (args.Length > 2)
        {
            // Check if last argument is integer (runAs)
            if (int.TryParse(args[^1], out int ra))
            {
                runAs = ra;
                if (args.Length > 3)
                    fileArgs = string.Join(' ', args.Skip(2).Take(args.Length - 3));
            }
            else
            {
                fileArgs = string.Join(' ', args.Skip(2));
            }
        }

        // Prevent duplicate aliases
        var validationResults = _itemValidator.ValidateAliases(aliases);
        if (validationResults.Any())
        {
            return validationResults;
        }

        // Create Result with Action to add the item
        results.Add(new Result
        {
            Title = $"Add item: {string.Join(", ", aliases)}",
            SubTitle = $"File: {fileOrUrl} {fileArgs}".Trim(),
            Score = int.MaxValue - 1000,
            IcoPath = _slickFlowIcon,
            Action = _ =>
            {
                var item = new Item
                {
                    FileName = fileOrUrl,
                    Arguments = fileArgs,
                    RunAs = runAs,
                    Aliases = aliases
                };

                // Add the item to the repository
                _itemRepo.AddItem(item);

                return true;
            }
        });

        return results;
    }

    private static List<string> ParseAliases(string raw) =>
        raw.Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Trim().ToLowerInvariant())
            .Where(a => a.Length > 0)
            .Distinct()
            .ToList();

    /// <summary>Ranked above the other "add" hints so it always shows first.</summary>
    private Result UsageResult() => new()
    {
        Title = "Usage: add <alias1|alias2> <file-or-url> [args...] [runas]",
        SubTitle = $"Or: add <alias1|alias2> {ScriptKeyword}  to create a new script",
        Score = int.MaxValue - 1000,
        IcoPath = _slickFlowIcon
    };

    /// <summary>"add &lt;aliases&gt;": offer to create a script, plus the usage hint.</summary>
    private List<Result> CreateScriptOptionResults(string rawAliases, List<string> aliases)
    {
        var validationResults = _itemValidator.ValidateAliases(aliases);
        if (validationResults.Any())
            return validationResults;

        // An alias that can't be a file name can still be added with a target, so keep the usage hint.
        var nameCheck = ScriptCreator.CheckName(FirstAlias(rawAliases));
        if (!nameCheck.IsValid)
            return new List<Result> { InvalidScriptNameResult(nameCheck), UsageResult() };

        return new List<Result>
        {
            new()
            {
                Title = "Create script file",
                SubTitle = $"New PowerShell, Python, JavaScript, TypeScript, Bash or AutoHotkey script for: {string.Join(", ", aliases)}",
                Score = int.MaxValue - 1001,
                IcoPath = _slickFlowIcon,
                Action = _ =>
                {
                    _api?.ChangeQuery($"add {QuoteIfNeeded(rawAliases)} {ScriptKeyword} ", requery: true);
                    return false;
                }
            },
            UsageResult(),
        };
    }

    /// <summary>"add &lt;aliases&gt; script [filter]": list the script languages.</summary>
    private List<Result> ScriptLanguageResults(string rawAliases, List<string> aliases, string filter)
    {
        var validationResults = _itemValidator.ValidateAliases(aliases);
        if (validationResults.Any())
            return validationResults;

        var scriptName = FirstAlias(rawAliases);
        var nameCheck = ScriptCreator.CheckName(scriptName);
        if (!nameCheck.IsValid)
            return new List<Result> { InvalidScriptNameResult(nameCheck) };

        var scriptsDir = _scriptsDir();
        var results = new List<Result>();
        var score = int.MaxValue - 1000;

        foreach (var language in ScriptCreator.Languages)
        {
            var displayName = ScriptCreator.DisplayName(language);
            if (!ScriptCreator.Matches(language, filter))
                continue;

            var fileName = nameCheck.BaseName + ScriptCreator.Extension(language);
            var exists = !string.IsNullOrWhiteSpace(scriptsDir) && File.Exists(Path.Combine(scriptsDir, fileName));
            var subTitle = exists
                ? $"Open existing {fileName} and add item: {string.Join(", ", aliases)}"
                : $"Create {fileName} and add item: {string.Join(", ", aliases)}";
            if (nameCheck.ChangeNote != null)
                subTitle += $" · {nameCheck.ChangeNote}";

            results.Add(new Result
            {
                Title = $"{displayName} script",
                SubTitle = subTitle,
                Score = score--,
                IcoPath = _slickFlowIcon,
                Action = _ =>
                {
                    try
                    {
                        var path = ScriptCreator.CreateScriptFile(scriptsDir, scriptName, language);
                        _itemRepo.AddItem(new Item
                        {
                            FileName = path,
                            Aliases = aliases
                        });
                        _openEditor(path);
                    }
                    catch (Exception ex)
                    {
                        _api?.ShowMsgError("SlickFlow: could not create script", ex.Message);
                    }

                    return true;
                }
            });
        }

        if (results.Count == 0)
        {
            results.Add(new Result
            {
                Title = "Select a script type: PowerShell, Python, JavaScript, TypeScript, Bash or AutoHotkey",
                Score = int.MaxValue - 1000,
                IcoPath = _slickFlowIcon
            });
        }

        return results;
    }

    /// <summary>The first alias as typed; scripts are named after it (stored aliases are lower-cased).</summary>
    private static string FirstAlias(string rawAliases) =>
        rawAliases.Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Trim())
            .FirstOrDefault(a => a.Length > 0) ?? string.Empty;

    private Result InvalidScriptNameResult(ScriptCreator.ScriptFileName nameCheck) => new()
    {
        Title = "Can't create a script with this name",
        SubTitle = $"{nameCheck.Error} Use a different first alias.",
        Score = int.MaxValue - 1001,
        IcoPath = _slickFlowIcon
    };

    private static string QuoteIfNeeded(string value) =>
        value.Contains(' ') ? $"\"{value}\"" : value;
}
