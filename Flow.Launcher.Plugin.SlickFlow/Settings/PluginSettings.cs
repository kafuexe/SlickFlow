using System.Collections.ObjectModel;
using Flow.Launcher.Plugin.SlickFlow.Items;

namespace Flow.Launcher.Plugin.SlickFlow.Settings;


public class Settings
{
  public string DbFilePath { get; set; } = string.Empty;
  public string IconDirPath { get; set; } = string.Empty;
  public string PythonPath { get; set; } = string.Empty;
  public bool UsePwsh { get; set; } = false;
  public string NodePath { get; set; } = string.Empty;
  public string BashPath { get; set; } = string.Empty;
  public string AutoHotkeyPath { get; set; } = string.Empty;

  /// <summary>Folder new scripts created with "add &lt;alias&gt; script" are saved in.</summary>
  public string ScriptsDirPath { get; set; } = string.Empty;

  /// <summary>Editor new scripts are opened in. Empty = Notepad.</summary>
  public string ScriptEditorPath { get; set; } = string.Empty;

}

static class SettingsLoader
{
  // Placeholder for future item-loading from a DB file in DbFilePath.
  public static void LoadItemsFileToSettings(Settings settings)
  {
    // Intentionally left blank for now. Items will be loaded from the DbFilePath later.
  }
}