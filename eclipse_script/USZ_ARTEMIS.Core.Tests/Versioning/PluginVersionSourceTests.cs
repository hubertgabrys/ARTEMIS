using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.Versioning;

/// <summary>
/// Guards the single source of the ESAPI plugin version in USZ_ARTEMIS/Version.props.
/// </summary>
public sealed class PluginVersionSourceTests
{
    private static readonly string PluginDirectory = FindPluginDirectory();

    [Fact]
    public void Version_props_defines_a_valid_four_part_assembly_version()
    {
        string version = ReadArtemisVersion();

        string[] parts = version.Split('.');
        Assert.Equal(4, parts.Length);
        foreach (string part in parts)
        {
            Assert.Matches("^[0-9]+$", part);
            // AssemblyVersion rejects components above 65534.
            Assert.InRange(int.Parse(part), 0, 65534);
        }
    }

    [Fact]
    public void Project_derives_dll_name_from_version_props()
    {
        string project = File.ReadAllText(Path.Combine(PluginDirectory, "USZ_ARTEMIS.csproj"));

        Assert.Contains("<Import Project=\"Version.props\" />", project);
        Assert.Contains("<AssemblyName>USZ_ARTEMIS_v$(ArtemisVersion).esapi</AssemblyName>", project);
    }

    [Fact]
    public void Version_literal_appears_only_in_version_props()
    {
        string version = ReadArtemisVersion();
        string[] extensions = { ".cs", ".csproj", ".xaml", ".config", ".json", ".props", ".targets" };
        string[] excludedDirectories = { "bin", "obj", "plugins" };

        string[] duplicates = Directory
            .EnumerateFiles(PluginDirectory, "*", SearchOption.AllDirectories)
            .Where(path => extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Where(path => !Path.GetRelativePath(PluginDirectory, path)
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => excludedDirectories.Contains(segment, StringComparer.OrdinalIgnoreCase)))
            .Where(path => !string.Equals(Path.GetFileName(path), "Version.props", StringComparison.OrdinalIgnoreCase))
            .Where(path => File.ReadAllText(path).Contains(version, StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(PluginDirectory, path))
            .ToArray();

        Assert.Empty(duplicates);
    }

    private static string ReadArtemisVersion()
    {
        XDocument props = XDocument.Load(Path.Combine(PluginDirectory, "Version.props"));
        XElement[] versions = props.Descendants()
            .Where(element => element.Name.LocalName == "ArtemisVersion")
            .ToArray();

        Assert.Single(versions);
        return versions[0].Value.Trim();
    }

    private static string FindPluginDirectory()
    {
        for (DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory != null;
             directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "USZ_ARTEMIS");
            if (File.Exists(Path.Combine(candidate, "Version.props")))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            "Could not locate USZ_ARTEMIS/Version.props above " + AppContext.BaseDirectory + ".");
    }
}
