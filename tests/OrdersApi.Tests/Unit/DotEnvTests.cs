using OrdersApi.Api;

namespace OrdersApi.Tests.Unit;

public class DotEnvTests
{
    [Fact]
    public void Parse_HandlesCommentsBlankLinesQuotesAndEqualsInValue()
    {
        var parsed = DotEnv.Parse(
        [
            "# comment",
            "",
            "PLAIN=value",
            "QUOTED=\"with spaces\"",
            "ConnectionStrings__Orders=Host=localhost;Password=a=b",
            "  SPACED  =  trimmed  ",
            "no-equals-sign",
            "=no-key",
        ]).ToDictionary(p => p.Key, p => p.Value);

        Assert.Equal(4, parsed.Count);
        Assert.Equal("value", parsed["PLAIN"]);
        Assert.Equal("with spaces", parsed["QUOTED"]);
        Assert.Equal("Host=localhost;Password=a=b", parsed["ConnectionStrings__Orders"]);
        Assert.Equal("trimmed", parsed["SPACED"]);
    }

    [Fact]
    public void Load_FindsFileInParentDirectory_AndNeverOverridesExistingVariables()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var (fromFile, alreadySet) = ($"DOTENV_TEST_NEW_{suffix}", $"DOTENV_TEST_SET_{suffix}");
        var root = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllLines(Path.Combine(root.FullName, ".env"), [$"{fromFile}=from-file", $"{alreadySet}=from-file"]);
            var child = root.CreateSubdirectory("src").CreateSubdirectory("project");
            Environment.SetEnvironmentVariable(alreadySet, "from-environment");

            DotEnv.Load(child.FullName);

            Assert.Equal("from-file", Environment.GetEnvironmentVariable(fromFile));
            Assert.Equal("from-environment", Environment.GetEnvironmentVariable(alreadySet));
        }
        finally
        {
            Environment.SetEnvironmentVariable(fromFile, null);
            Environment.SetEnvironmentVariable(alreadySet, null);
            root.Delete(recursive: true);
        }
    }
}
