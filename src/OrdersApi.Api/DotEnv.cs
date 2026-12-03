namespace OrdersApi.Api;

// Carrega o .env da raiz do repo (dev local). Procura subindo a partir da pasta atual,
// então funciona com `dotnet run` na raiz ou dentro do projeto.
// Nunca sobrescreve variáveis já definidas: em container/AWS vale o ambiente real.
public static class DotEnv
{
    public static void Load()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, ".env");
            if (!File.Exists(file)) continue;

            foreach (var raw in File.ReadAllLines(file))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;

                var eq = line.IndexOf('=');
                if (eq <= 0) continue;

                var key = line[..eq].Trim();
                var value = line[(eq + 1)..].Trim().Trim('"');
                if (Environment.GetEnvironmentVariable(key) is null)
                    Environment.SetEnvironmentVariable(key, value);
            }
            return;
        }
    }
}
