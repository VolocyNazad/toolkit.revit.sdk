using Xunit;

namespace Toolkit.Revit.Sdk.Tests;

/// <summary>
/// Tests for the <c>RepackAddinFiles</c> target, which merges dependency assemblies into the add-in
/// assembly and removes the unmerged leftovers from the output directory.
/// </summary>
public sealed class RepackAddinFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "Toolkit.Revit.Sdk.Tests",
        $"repack test {Guid.NewGuid():N}");

    private string OutputDirectory => Path.Combine(_root, "bin", "output dir");

    private string IntermediateDirectory => Path.Combine(_root, "obj", "intermediate dir");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Repack_RestoresFreshAssemblyAndRemovesLeftoverFiles()
    {
        Directory.CreateDirectory(OutputDirectory);
        Directory.CreateDirectory(IntermediateDirectory);

        var outputAssembly = WriteOutput("MyAddin.dll", "old merged assembly");
        WriteOutput("MyAddin.pdb", "main symbols");
        WriteOutput("Dependency.dll", "dependency");
        WriteOutput("Dependency.pdb", "dependency symbols");
        WriteOutput("Excluded.dll", "excluded dependency");
        WriteOutput("Excluded.pdb", "excluded dependency symbols");
        WriteOutput("Orphan.pdb", "orphan symbols");

        var freshAssembly = Path.Combine(IntermediateDirectory, "MyAddin.dll");
        File.WriteAllText(freshAssembly, "fresh compilation");

        var referenceDirectory = Path.Combine(_root, "reference dir") + Path.DirectorySeparatorChar;
        var xml = $"""
            <Project>
              <PropertyGroup>
                <AssemblyName>MyAddin</AssemblyName>
                <Configuration>Test</Configuration>
                <IsRepackable>true</IsRepackable>
                <OutputPath>{OutputDirectory}{Path.DirectorySeparatorChar}</OutputPath>
                <IntermediateOutputPath>{IntermediateDirectory}{Path.DirectorySeparatorChar}</IntermediateOutputPath>
                <TargetPath>{outputAssembly}</TargetPath>
                <RepackBinariesExcludes>Excluded.dll</RepackBinariesExcludes>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="ILRepack" Version="2.0.49" />
                <IntermediateAssembly Include="{freshAssembly}" />
                <ReferencePath Include="{referenceDirectory}Some.Reference.dll" />
              </ItemGroup>
              <Import Project="{SdkPaths.File("RepackAddinFiles.targets")}" />
            </Project>
            """;

        var projectInstance = TestProjectFactory.CreateProjectInstance(xml);
        var logger = new InMemoryLogger();

        var success = projectInstance.Build(["RepackAddinFiles"], [logger]);

        Assert.True(success, string.Join(Environment.NewLine, logger.Errors));
        Assert.Empty(logger.Errors);
        Assert.Equal("fresh compilation", File.ReadAllText(outputAssembly));
        Assert.True(File.Exists(Path.Combine(OutputDirectory, "MyAddin.pdb")));
        Assert.True(File.Exists(Path.Combine(OutputDirectory, "Excluded.dll")));
        Assert.True(File.Exists(Path.Combine(OutputDirectory, "Excluded.pdb")));
        Assert.False(File.Exists(Path.Combine(OutputDirectory, "Dependency.dll")));
        Assert.False(File.Exists(Path.Combine(OutputDirectory, "Dependency.pdb")));
        Assert.False(File.Exists(Path.Combine(OutputDirectory, "Orphan.pdb")));

        var responseFile = Path.Combine(IntermediateDirectory, "ILRepack.rsp");
        Assert.True(File.Exists(responseFile));
        var arguments = File.ReadAllLines(responseFile);
        Assert.Contains($"/out:{outputAssembly}", arguments);
        Assert.Contains($"/lib:{referenceDirectory}", arguments);
        Assert.Equal(1, arguments.Count(argument => argument == outputAssembly));
        Assert.DoesNotContain(
            arguments,
            argument => argument.EndsWith("Excluded.dll", StringComparison.OrdinalIgnoreCase));
    }

    private string WriteOutput(string fileName, string content)
    {
        var path = Path.Combine(OutputDirectory, fileName);
        File.WriteAllText(path, content);
        return path;
    }
}
