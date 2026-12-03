namespace OrdersApi.Api;

// Carrega o .env da raiz do repo (dev local). Procura subindo a partir da pasta atual,
// então funciona com `dotnet run` na raiz ou dentro do projeto.
// Nunca sobrescreve variáveis já definidas: em container/AWS vale o ambiente real.
public static class DotEnv
{
    public static void Load(string? startDirectory = null)
    {
        for (var dir = new DirectoryInfo(startDirectory ?? Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, ".env");
            if (!File.Exists(file)) continue;

            foreach (var (key, value) in Parse(File.ReadAllLines(file)))
                if (Environment.GetEnvironmentVariable(key) is null)
                    Environment.SetEnvironmentVariable(key, value);
            return;
        }
    }

    // KEY=VALUE por linha; ignora vazias e comentários; o valor pode conter '=' e vir entre aspas.
    public static IEnumerable<(string Key, string Value)> Parse(IEnumerable<string> lines)
    {
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;

            yield return (line[..eq].Trim(), line[(eq + 1)..].Trim().Trim('"'));
        }
    }
}
