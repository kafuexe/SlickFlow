using FluentAssertions;
using Moq;
using Flow.Launcher.Plugin;
using Flow.Launcher.Plugin.SlickFlow.Commands.CommandHandlers;
using Flow.Launcher.Plugin.SlickFlow.Items;
using Flow.Launcher.Plugin.SlickFlow.Items.Abstract;
using Flow.Launcher.Plugin.SlickFlow.items;

namespace SlickFlow.Tests.Unit.Commands;

public class AddScriptCommandTests : IDisposable
{
    private readonly Mock<IItemRepository> _mockRepo = new();
    private readonly Mock<IPublicAPI> _api = new();
    private readonly List<string> _opened = new();
    private readonly string _scriptsDir;
    private readonly AddCommandHandler _handler;

    public AddScriptCommandTests()
    {
        _scriptsDir = Path.Combine(Path.GetTempPath(), "SlickFlowScriptTests_" + Guid.NewGuid());
        _mockRepo.Setup(r => r.GetAllItems()).Returns(new List<Item>());
        var validator = new ItemValidator(_mockRepo.Object, "icon.ico");
        _handler = new AddCommandHandler(_mockRepo.Object, validator, "icon.ico",
            _api.Object, () => _scriptsDir, path => _opened.Add(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_scriptsDir))
            Directory.Delete(_scriptsDir, true);
    }

    [Fact]
    public void CreateScriptFile_RewritesQueryToScriptStep()
    {
        var create = _handler.Handle(new[] { "aliasOne|anotherAlias" })
            .Single(r => r.Title == "Create script file");

        var close = create.Action(new ActionContext());

        close.Should().BeFalse();
        _api.Verify(a => a.ChangeQuery("add aliasOne|anotherAlias script ", true), Times.Once);
    }

    [Fact]
    public void ScriptStep_ListsAllLanguages()
    {
        var results = _handler.Handle(new[] { "aliasOne", "script" });
        results.Select(r => r.Title).Should().Equal(
            "PowerShell script", "Python script", "JavaScript (Node.js) script",
            "TypeScript (Node.js) script", "Bash script", "AutoHotkey script");
    }

    [Theory]
    [InlineData("js", "JavaScript (Node.js) script")]
    [InlineData("ts", "TypeScript (Node.js) script")]
    [InlineData("type", "TypeScript (Node.js) script")]
    [InlineData("sh", "Bash script")]
    [InlineData("bash", "Bash script")]
    [InlineData("ahk", "AutoHotkey script")]
    [InlineData("auto", "AutoHotkey script")]
    [InlineData("ps1", "PowerShell script")]
    public void ScriptStep_FiltersByNameOrExtension(string filter, string expected)
    {
        var results = _handler.Handle(new[] { "aliasOne", "script", filter });
        results.Select(r => r.Title).Should().Equal(expected);
    }

    [Theory]
    [InlineData("JavaScript (Node.js) script", "tool.js")]
    [InlineData("TypeScript (Node.js) script", "tool.ts")]
    [InlineData("Bash script", "tool.sh")]
    [InlineData("AutoHotkey script", "tool.ahk")]
    public void PickingNewLanguage_CreatesFileWithItsExtension(string title, string fileName)
    {
        _handler.Handle(new[] { "tool", "script" })
            .Single(r => r.Title == title)
            .Action(new ActionContext());

        var expected = Path.Combine(_scriptsDir, fileName);
        File.Exists(expected).Should().BeTrue();
        _opened.Should().Equal(expected);
        _mockRepo.Verify(r => r.AddItem(It.Is<Item>(i => i.FileName == expected)), Times.Once);
    }

    [Fact]
    public void BashScript_StartsWithShebangAndUnixLineEnding()
    {
        _handler.Handle(new[] { "tool", "script", "bash" }).Single().Action(new ActionContext());
        File.ReadAllText(Path.Combine(_scriptsDir, "tool.sh")).Should().Be("#!/usr/bin/env bash\n");
    }

    [Fact]
    public void ScriptStep_FiltersByTypedLanguage()
    {
        var results = _handler.Handle(new[] { "aliasOne", "script", "py" });
        results.Select(r => r.Title).Should().Equal("Python script");
    }

    [Fact]
    public void ScriptStep_DuplicateAlias_ReturnsValidationError()
    {
        _mockRepo.Setup(r => r.GetAllItems()).Returns(new List<Item>
        {
            new Item("1", "x.exe", new[] { "aliasone" })
        });
        var results = _handler.Handle(new[] { "aliasOne", "script" });
        results.Should().ContainSingle().Which.Title.Should().Contain("already exists");
    }

    [Fact]
    public void PickingLanguage_CreatesFileNamedAfterFirstAlias_AddsItem_OpensEditor()
    {
        Item? added = null;
        _mockRepo.Setup(r => r.AddItem(It.IsAny<Item>())).Callback<Item>(i => added = i);

        var ps = _handler.Handle(new[] { "aliasOne|anotherAlias", "script" })
            .Single(r => r.Title == "PowerShell script");
        ps.Action(new ActionContext()).Should().BeTrue();

        var expected = Path.Combine(_scriptsDir, "aliasOne.ps1");
        File.Exists(expected).Should().BeTrue();
        added.Should().NotBeNull();
        added!.FileName.Should().Be(expected);
        added.Aliases.Should().Equal("aliasone", "anotheralias");
        _opened.Should().Equal(expected);
    }

    [Fact]
    public void PickingLanguage_ExistingFile_IsReusedNotOverwritten()
    {
        Directory.CreateDirectory(_scriptsDir);
        var existing = Path.Combine(_scriptsDir, "tool.py");
        File.WriteAllText(existing, "print('hi')");

        _handler.Handle(new[] { "tool", "script" })
            .Single(r => r.Title == "Python script")
            .Action(new ActionContext());

        File.ReadAllText(existing).Should().Be("print('hi')");
        _opened.Should().Equal(existing);
        _mockRepo.Verify(r => r.AddItem(It.Is<Item>(i => i.FileName == existing)), Times.Once);
    }

    [Fact]
    public void ScriptKeywordWithExtraArgs_IsNormalAdd()
    {
        var results = _handler.Handle(new[] { "s", "script", "a", "b" });
        results.Should().ContainSingle().Which.Title.Should().Contain("Add item");
    }
}

public class ScriptCreatorTests
{
    [Fact]
    public void BuildEditorStartInfo_EmptyEditor_UsesNotepad()
    {
        var psi = ScriptCreator.BuildEditorStartInfo("", @"C:\s\a.ps1");
        psi.FileName.Should().Be("notepad.exe");
        psi.Arguments.Should().Be("\"C:\\s\\a.ps1\"");
    }

    [Fact]
    public void BuildEditorStartInfo_ConfiguredEditor_IsUsed()
    {
        var psi = ScriptCreator.BuildEditorStartInfo("\"C:\\VS Code\\Code.exe\"", @"C:\s\a.py");
        psi.FileName.Should().Be(@"C:\VS Code\Code.exe");
    }

    [Fact]
    public void GetScriptPath_StripsIllegalCharacters()
    {
        ScriptCreator.GetScriptPath(@"C:\s", "a:b", ScriptLanguage.Python)
            .Should().Be(@"C:\s\ab.py");
    }

    [Theory]
    [InlineData("../../../test", "test")]
    [InlineData(@"..\..\evil", "evil")]
    [InlineData("C:evil", "Cevil")]
    [InlineData("test/name", "testname")]
    public void PathTraversal_StaysInsideScriptsFolder(string name, string expectedBase)
    {
        var path = ScriptCreator.GetScriptPath(@"C:\s", name, ScriptLanguage.PowerShell);
        path.Should().Be($@"C:\s\{expectedBase}.ps1");
        Path.GetDirectoryName(path).Should().Be(@"C:\s");
    }

    [Fact]
    public void CheckName_PlainName_HasNoNote()
    {
        var result = ScriptCreator.CheckName("backup");
        result.IsValid.Should().BeTrue();
        result.BaseName.Should().Be("backup");
        result.ChangeNote.Should().BeNull();
    }

    [Fact]
    public void CheckName_RemovedCharacters_AreReported()
    {
        var result = ScriptCreator.CheckName("a/b:c");
        result.BaseName.Should().Be("abc");
        result.ChangeNote.Should().Be("removed / : (not allowed in file names)");
    }

    [Fact]
    public void CheckName_TrimmedDots_AreReported()
    {
        var result = ScriptCreator.CheckName("../x");
        result.BaseName.Should().Be("x");
        result.ChangeNote.Should().Be("removed /, trimmed dots at the ends (not allowed in file names)");
    }

    [Theory]
    [InlineData("..")]
    [InlineData("/")]
    [InlineData("::")]
    public void CheckName_NothingUsable_IsRejected(string name)
    {
        var result = ScriptCreator.CheckName(name);
        result.IsValid.Should().BeFalse();
        result.Error.Should().Contain("no characters");
        FluentActions.Invoking(() => ScriptCreator.GetScriptPath(@"C:\s", name, ScriptLanguage.Python))
            .Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("con")]
    [InlineData("NUL")]
    [InlineData("com1")]
    [InlineData("Lpt9")]
    [InlineData("aux.backup")]
    public void CheckName_ReservedDeviceName_IsRejected(string name)
    {
        var result = ScriptCreator.CheckName(name);
        result.IsValid.Should().BeFalse();
        result.Error.Should().Contain("reserves for devices");
    }

    [Theory]
    [InlineData("console")]
    [InlineData("com10")]
    [InlineData("nullable")]
    public void CheckName_NamesThatOnlyStartLikeDevices_AreAllowed(string name)
    {
        ScriptCreator.CheckName(name).IsValid.Should().BeTrue();
    }
}

public class AddScriptNameTests : IDisposable
{
    private readonly Mock<IItemRepository> _mockRepo = new();
    private readonly string _scriptsDir;
    private readonly AddCommandHandler _handler;

    public AddScriptNameTests()
    {
        _scriptsDir = Path.Combine(Path.GetTempPath(), "SlickFlowScriptNameTests_" + Guid.NewGuid());
        _mockRepo.Setup(r => r.GetAllItems()).Returns(new List<Item>());
        var validator = new ItemValidator(_mockRepo.Object, "icon.ico");
        _handler = new AddCommandHandler(_mockRepo.Object, validator, "icon.ico",
            null, () => _scriptsDir, _ => { });
    }

    public void Dispose()
    {
        if (Directory.Exists(_scriptsDir))
            Directory.Delete(_scriptsDir, true);
    }

    [Fact]
    public void Subtitle_ShowsCleanedFileNameAndWhatChanged()
    {
        var ps = _handler.Handle(new[] { "../../test", "script", "power" }).Single();
        ps.SubTitle.Should().StartWith("Create test.ps1 and add item: ../../test");
        ps.SubTitle.Should().Contain("removed /");
        ps.SubTitle.Should().NotContain("../../test.ps1");
    }

    [Fact]
    public void Subtitle_PlainName_HasNoNote()
    {
        var ps = _handler.Handle(new[] { "backup", "script", "power" }).Single();
        ps.SubTitle.Should().Be("Create backup.ps1 and add item: backup");
    }

    [Fact]
    public void Subtitle_ExistingFile_SaysItIsOpened()
    {
        Directory.CreateDirectory(_scriptsDir);
        File.WriteAllText(Path.Combine(_scriptsDir, "ab.ps1"), "");

        var ps = _handler.Handle(new[] { "a/b", "script", "power" }).Single();
        ps.SubTitle.Should().StartWith("Open existing ab.ps1 and add item: a/b");
    }

    [Fact]
    public void UnusableName_AtCreateStep_ShowsErrorAndUsage_NoCreateOption()
    {
        var results = _handler.Handle(new[] { "con" });
        results.Select(r => r.Title).Should().Contain("Can't create a script with this name");
        results.Should().Contain(r => r.Title.Contains("Usage"));
        results.Should().NotContain(r => r.Title == "Create script file");
    }

    [Fact]
    public void UnusableName_AtTypeStep_ShowsOnlyError()
    {
        var results = _handler.Handle(new[] { "..", "script" });
        results.Should().ContainSingle().Which.Title.Should().Be("Can't create a script with this name");
        results[0].Action.Should().BeNull();
    }

    [Fact]
    public void UnusableFirstAlias_IsWhatMatters()
    {
        // The file is named after the first alias only.
        _handler.Handle(new[] { "nul|backup", "script" })
            .Should().ContainSingle().Which.Title.Should().Be("Can't create a script with this name");
        _handler.Handle(new[] { "backup|nul", "script" })
            .Should().HaveCount(ScriptCreator.Languages.Count);
    }
}
