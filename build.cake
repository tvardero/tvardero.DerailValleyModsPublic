var target = Argument("target", "PackMod");
var configuration = Argument("configuration", "Release");
var projectName = Argument("project", "tvardero.USSignals");
var modVersion = Argument("modVersion", string.Empty);

var projectPath = $"./src/{projectName}";
var distPath = $"./dist/{projectName}";

Task("Clean")
    .Does(() =>
{
    DotNetClean(projectPath, new DotNetCleanSettings { Configuration = configuration });
    if (DirectoryExists("./dist")) CleanDirectory("./dist");
});

// Produces ./dist/{project}-{version}.zip, which Unity Mod Manager installs from its Mods tab.
Task("PackMod")
    .IsDependentOn("Clean")
    .Does(() =>
{
    DotNetBuild(projectPath, new DotNetBuildSettings { Configuration = configuration });

    CreateDirectory(distPath);
    CopyDirectory($"{projectPath}/Assets", distPath);

    var binPath = $"{projectPath}/bin/{configuration}/net48";
    CopyFileToDirectory($"{binPath}/{projectName}.dll", distPath);
    CopyFileToDirectory($"{binPath}/tvardero.JetBrains.Annotations.dll", distPath);

    var info = System.IO.File.ReadAllText($"{distPath}/Info.json");
    if (!string.IsNullOrEmpty(modVersion))
    {
        info = System.Text.RegularExpressions.Regex.Replace(info, "\"Version\": \"[^\"]*\"", $"\"Version\": \"{modVersion}\"");
        System.IO.File.WriteAllText($"{distPath}/Info.json", info);
    }

    var version = System.Text.RegularExpressions.Regex.Match(info, "\"Version\": \"([^\"]*)\"").Groups[1].Value;
    var zipPath = $"./dist/{projectName}-{version}.zip";
    // The zip holds one folder named after the mod id.
    System.IO.Compression.ZipFile.CreateFromDirectory(distPath, zipPath, System.IO.Compression.CompressionLevel.Optimal, true);
    Information($"Packed {zipPath}");
});

RunTarget(target);
