using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Flow.Launcher.Plugin.SlickFlow.Import;
using Flow.Launcher.Plugin.SlickFlow.Items;
using Flow.Launcher.Plugin.SlickFlow.Settings;
using Flow.Launcher.Plugin.SlickFlow.Utils;
using Flow.Launcher.Plugin.SlickFlow.ViewModels.Item;

namespace Flow.Launcher.Plugin.SlickFlow.ViewModels.Settings;

public enum ItemSortMode
{
    Recent,
    Name,
    ExecCount,
}

public class SettingsViewModel : INotifyPropertyChanged
{
    private readonly Plugin.SlickFlow.Settings.Settings _settings;
    private readonly ItemRepository _repo;
    private readonly ISettingsDialogService _dialogs;
    private readonly string _slickRunDir;
    private List<ItemViewModel> _allItems = new();

    private ObservableCollection<ItemViewModel> _items = new();
    public ObservableCollection<ItemViewModel> Items
    {
        get => _items;
        private set
        {
            _items = value;
            OnPropertyChanged(nameof(Items));
        }
    }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value) return;
            _searchText = value;
            OnPropertyChanged(nameof(SearchText));
            FilterItems();
        }
    }

    public static List<KeyValuePair<ItemSortMode, string>> SortOptions { get; } = new()
    {
        new(ItemSortMode.Recent, "Recently added"),
        new(ItemSortMode.Name, "Name"),
        new(ItemSortMode.ExecCount, "Most executed"),
    };

    private ItemSortMode _sortMode = ItemSortMode.Recent;
    public ItemSortMode SortMode
    {
        get => _sortMode;
        set
        {
            if (_sortMode == value) return;
            _sortMode = value;
            OnPropertyChanged(nameof(SortMode));
            FilterItems();
        }
    }

    public const string ReadmeUrl = "https://github.com/kafuexe/SlickFlow#readme";

    /// <param name="repo">The item repository.</param>
    /// <param name="dialogs">Dialog service; defaults to the WinForms implementation.</param>
    /// <param name="slickRunDir">Folder the SlickRun import dialog opens in; defaults to %APPDATA%\SlickRun.</param>
    public SettingsViewModel(ItemRepository repo, ISettingsDialogService? dialogs = null, string? slickRunDir = null)
    {
        _settings = SettingsManager.Load();
        _repo = repo;
        _dialogs = dialogs ?? new SettingsDialogService();
        _slickRunDir = slickRunDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlickRun");

        // DB file
        _dbFilePath = _settings.DbFilePath;
        SavedDbPath = _settings.DbFilePath;

        // Icon directory
        _iconDirPath = _settings.IconDirPath ;
        SavedIconDirPath = _settings.IconDirPath ;

        // Script interpreters
        _pythonPath = _settings.PythonPath;
        _usePwsh = _settings.UsePwsh;
        _nodePath = _settings.NodePath;
        _bashPath = _settings.BashPath;
        _autoHotkeyPath = _settings.AutoHotkeyPath;

        // Script creation
        _scriptsDirPath = _settings.ScriptsDirPath;
        _scriptEditorPath = _settings.ScriptEditorPath;

        // Commands
        SaveCommand = new RelayCommand(_ => Save());
        BrowseDbFolderCommand = new RelayCommand(_ => BrowseDbFile());
        BrowseIconFolderCommand = new RelayCommand(_ => BrowseIconFolder());
        BrowsePythonCommand = new RelayCommand(_ => BrowsePython());
        BrowseScriptsFolderCommand = new RelayCommand(_ => BrowseScriptsFolder());
        BrowseScriptEditorCommand = new RelayCommand(_ => BrowseScriptEditor());
        BrowseNodeCommand = new RelayCommand(_ => BrowseNode());
        BrowseBashCommand = new RelayCommand(_ => BrowseBash());
        BrowseAutoHotkeyCommand = new RelayCommand(_ => BrowseAutoHotkey());
        ReloadItemsCommand = new RelayCommand(_ => ReloadItems());
        AddItemCommand = new RelayCommand(_ => AddItem());
        ImportSlickRunCommand = new RelayCommand(_ => ImportSlickRun());
        OpenHelpCommand = new RelayCommand(_ => _dialogs.OpenUrl(ReadmeUrl));
        //Items:
        ReloadItems();

    }

    #region DB File Properties

    private string _dbFilePath = string.Empty;
    public string DbFilePath
    {
        get => _dbFilePath;
        set
        {
            if (_dbFilePath == value) return;
            _dbFilePath = value;
            OnPropertyChanged(nameof(DbFilePath));
        }
    }

    private string _savedDbPath = string.Empty;
    public string SavedDbPath
    {
        get => _savedDbPath;
        private set
        {
            if (_savedDbPath == value) return;
            _savedDbPath = value;
            OnPropertyChanged(nameof(SavedDbPath));
        }
    }

    #endregion

    #region Icon Directory Properties

    private string _iconDirPath = string.Empty;
    public string IconDirPath
    {
        get => _iconDirPath;
        set
        {
            if (_iconDirPath == value) return;
            _iconDirPath = value;
            OnPropertyChanged(nameof(IconDirPath));
        }
    }

    private string _savedIconDirPath = string.Empty;
    public string SavedIconDirPath
    {
        get => _savedIconDirPath;
        private set
        {
            if (_savedIconDirPath == value) return;
            _savedIconDirPath = value;
            OnPropertyChanged(nameof(SavedIconDirPath));
        }
    }

    #endregion

    #region Script Properties

    private string _pythonPath = string.Empty;
    public string PythonPath
    {
        get => _pythonPath;
        set
        {
            if (_pythonPath == value) return;
            _pythonPath = value;
            OnPropertyChanged(nameof(PythonPath));
        }
    }

    private bool _usePwsh;
    public bool UsePwsh
    {
        get => _usePwsh;
        set
        {
            if (_usePwsh == value) return;
            _usePwsh = value;
            OnPropertyChanged(nameof(UsePwsh));
        }
    }

    private string _scriptsDirPath = string.Empty;
    public string ScriptsDirPath
    {
        get => _scriptsDirPath;
        set
        {
            if (_scriptsDirPath == value) return;
            _scriptsDirPath = value;
            OnPropertyChanged(nameof(ScriptsDirPath));
        }
    }

    private string _scriptEditorPath = string.Empty;
    public string ScriptEditorPath
    {
        get => _scriptEditorPath;
        set
        {
            if (_scriptEditorPath == value) return;
            _scriptEditorPath = value;
            OnPropertyChanged(nameof(ScriptEditorPath));
        }
    }

    private string _nodePath = string.Empty;
    public string NodePath
    {
        get => _nodePath;
        set
        {
            if (_nodePath == value) return;
            _nodePath = value;
            OnPropertyChanged(nameof(NodePath));
        }
    }

    private string _bashPath = string.Empty;
    public string BashPath
    {
        get => _bashPath;
        set
        {
            if (_bashPath == value) return;
            _bashPath = value;
            OnPropertyChanged(nameof(BashPath));
        }
    }

    private string _autoHotkeyPath = string.Empty;
    public string AutoHotkeyPath
    {
        get => _autoHotkeyPath;
        set
        {
            if (_autoHotkeyPath == value) return;
            _autoHotkeyPath = value;
            OnPropertyChanged(nameof(AutoHotkeyPath));
        }
    }

    #endregion

    #region Commands

    public ICommand SaveCommand { get; }
    public ICommand BrowseDbFolderCommand { get; }
    public ICommand BrowseIconFolderCommand { get; }
    public ICommand BrowsePythonCommand { get; }
    public ICommand BrowseScriptsFolderCommand { get; }
    public ICommand BrowseScriptEditorCommand { get; }
    public ICommand BrowseNodeCommand { get; }
    public ICommand BrowseBashCommand { get; }
    public ICommand BrowseAutoHotkeyCommand { get; }
    public ICommand ReloadItemsCommand { get; }
    public ICommand AddItemCommand { get; }
    public ICommand ImportSlickRunCommand { get; }
    public ICommand OpenHelpCommand { get; }

    #endregion

    #region Methods

    public void Save()
    {
        _settings.DbFilePath = DbFilePath ?? string.Empty;
        _settings.IconDirPath = IconDirPath ?? string.Empty;
        _settings.PythonPath = PythonPath ?? string.Empty;
        _settings.UsePwsh = UsePwsh;
        _settings.ScriptsDirPath = ScriptsDirPath ?? string.Empty;
        _settings.ScriptEditorPath = ScriptEditorPath ?? string.Empty;
        _settings.NodePath = NodePath ?? string.Empty;
        _settings.BashPath = BashPath ?? string.Empty;
        _settings.AutoHotkeyPath = AutoHotkeyPath ?? string.Empty;

        SettingsManager.Save(_settings);
        ScriptLauncher.PythonPath = _settings.PythonPath;
        ScriptLauncher.UsePwsh = _settings.UsePwsh;
        ScriptCreator.ScriptsDirPath = _settings.ScriptsDirPath;
        ScriptCreator.EditorPath = _settings.ScriptEditorPath;
        ScriptLauncher.NodePath = _settings.NodePath;
        ScriptLauncher.BashPath = _settings.BashPath;
        ScriptLauncher.AutoHotkeyPath = _settings.AutoHotkeyPath;

        SavedDbPath = _settings.DbFilePath;
        SavedIconDirPath = _settings.IconDirPath;
    }

    private void BrowsePython() =>
        PythonPath = BrowseExecutable("Select python.exe",
            "Python interpreter (python.exe)|python.exe|Executables (*.exe)|*.exe", "python.exe", PythonPath);

    private void BrowseNode() =>
        NodePath = BrowseExecutable("Select node.exe",
            "Node.js (node.exe)|node.exe|Executables (*.exe)|*.exe", "node.exe", NodePath);

    private void BrowseBash() =>
        BashPath = BrowseExecutable("Select bash.exe (e.g. Git Bash)",
            "Bash (bash.exe)|bash.exe|Executables (*.exe)|*.exe", "bash.exe", BashPath);

    private void BrowseAutoHotkey() =>
        AutoHotkeyPath = BrowseExecutable("Select the AutoHotkey executable",
            "AutoHotkey (AutoHotkey*.exe)|AutoHotkey*.exe|Executables (*.exe)|*.exe", "", AutoHotkeyPath);

    /// <summary>
    /// Shows a file picker for an interpreter executable, starting in the folder of
    /// <paramref name="current"/>. Returns the chosen file, or <paramref name="current"/>
    /// unchanged when the dialog is cancelled.
    /// </summary>
    private static string BrowseExecutable(string title, string filter, string fileName, string current)
    {
        try
        {
            using var dlg = new OpenFileDialog
            {
                Title = title,
                Filter = filter,
                FileName = fileName
            };

            if (!string.IsNullOrWhiteSpace(current))
            {
                var dir = Directory.Exists(current) ? current : Path.GetDirectoryName(current);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    dlg.InitialDirectory = dir;
            }

            if (dlg.ShowDialog() == DialogResult.OK)
                return dlg.FileName;
        }
        catch { }

        return current;
    }

    private void BrowseScriptsFolder()
    {
        try
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Select folder for new scripts"
            };

            if (!string.IsNullOrWhiteSpace(ScriptsDirPath) && Directory.Exists(ScriptsDirPath))
                dlg.SelectedPath = ScriptsDirPath;

            if (dlg.ShowDialog() == DialogResult.OK)
                ScriptsDirPath = dlg.SelectedPath;
        }
        catch { }
    }

    private void BrowseScriptEditor()
    {
        try
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select the editor new scripts open in",
                Filter = "Programs (*.exe;*.cmd;*.bat)|*.exe;*.cmd;*.bat|All files (*.*)|*.*"
            };

            if (!string.IsNullOrWhiteSpace(ScriptEditorPath))
            {
                var dir = Path.GetDirectoryName(ScriptEditorPath.Trim('"'));
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    dlg.InitialDirectory = dir;
            }

            if (dlg.ShowDialog() == DialogResult.OK)
                ScriptEditorPath = dlg.FileName;
        }
        catch { }
    }

    private void BrowseDbFile()
    {
        try
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select the db File",
                Filter = "JSON files (*.json)|*.json",
                FileName = "SlickFlow.json"
            };

            if (!string.IsNullOrWhiteSpace(DbFilePath))
                dlg.InitialDirectory = Path.GetDirectoryName(DbFilePath);

            if (dlg.ShowDialog() == DialogResult.OK)
                DbFilePath = dlg.FileName;
        }
        catch { }
    }

    private void BrowseIconFolder()
    {
        try
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Select folder for icons"
            };

            if (!string.IsNullOrWhiteSpace(IconDirPath) && Directory.Exists(IconDirPath))
                dlg.SelectedPath = IconDirPath;

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                IconDirPath = dlg.SelectedPath;
                if (!Directory.Exists(IconDirPath))
                    Directory.CreateDirectory(IconDirPath);
            }
        }
        catch { }
    }

    private void ReloadItems()
    {
        _allItems.Clear();
        var tempItems = _repo.GetAllItems();
        tempItems.Reverse();
        foreach (var item in tempItems)
        {
            var vm = new ItemViewModel(item, _repo);
            vm.Deleted += ReloadItems;
            _allItems.Add(vm);
        }
        FilterItems();
    }

    private void FilterItems()
    {
        var filtered = string.IsNullOrWhiteSpace(_searchText)
            ? _allItems
            : _allItems.Where(i => i.AliasesString
                .Contains(_searchText, StringComparison.OrdinalIgnoreCase));

        // _allItems is already in "recently added" order.
        filtered = _sortMode switch
        {
            ItemSortMode.Name => filtered.OrderBy(i => i.AliasesString, StringComparer.OrdinalIgnoreCase),
            ItemSortMode.ExecCount => filtered.OrderByDescending(i => i.ExecCount),
            _ => filtered,
        };

        // Swap the whole collection so the ListBox gets a single reset
        // instead of one CollectionChanged (and layout pass) per item.
        Items = new ObservableCollection<ItemViewModel>(filtered);
    }

    private void AddItem()
    {
        var baseAlias = "New Item";
        var alias = baseAlias;
        var index = 2;
        
        while (_repo.GetItemByAlias(alias) != null)
        {
            if (index > 10000) // safety guard
                throw new InvalidOperationException(
                    "Failed to generate unique alias.");

            alias = $"{baseAlias} {index}";
            index++;
        }
        var newItem = new Items.Item()
        {
            Aliases = new List<string> { alias }
        };

        _repo.AddItem(newItem);
        ReloadItems();

    }

    /// <summary>
    /// Additively imports SlickRun MagicWords from a user-picked .qrs / .srl file, refreshes the
    /// list once (a single collection swap, see <see cref="FilterItems"/>) and shows a summary.
    /// </summary>
    private void ImportSlickRun()
    {
        var initialDir = Directory.Exists(_slickRunDir) ? _slickRunDir : null;
        var path = _dialogs.PickSlickRunFile(initialDir);
        if (string.IsNullOrEmpty(path))
            return;

        SlickRunImportResult result;
        try
        {
            result = new SlickRunImporter(_repo, _settings.IconDirPath).ImportFile(path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Import from SlickRun", $"Could not import '{path}':{Environment.NewLine}{ex.Message}", isError: true);
            return;
        }

        if (result.ImportedCount > 0)
            ReloadItems();

        _dialogs.ShowMessage("Import from SlickRun", result.ToSummary());
    }

    #endregion

    #region INotifyPropertyChanged


    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    #endregion
}
