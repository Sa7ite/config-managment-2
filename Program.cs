try
{
    var parser = new CommandLineParser();
    var options = parser.Parse(args);
    
    // получаем и выводим зависимости
    var mavenService = new MavenService();
    var dependencies = await mavenService.GetDependenciesAsync(options);
    
    Console.WriteLine($"\nDirect dependencies for {options.PackageName}:{options.PackageVersion}");
    foreach (var dependency in dependencies)
    {
        Console.WriteLine($"  - {dependency.GroupId}:{dependency.ArtifactId}:{dependency.Version}");
    }
}
catch (CommandLineParseException ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Error: {ex.Message}");
    Console.ResetColor();
    Console.WriteLine("\nUse --help for usage information.");
    Environment.Exit(1);
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Unexpected error: {ex.Message}");
    Console.ResetColor();
    Environment.Exit(1);
}



public class CommandLineOptions
{
    public string? PackageName { get; set; }
    public string? RepositoryUrl { get; set; }
    public string? PackageVersion { get; set; }
}

public class CommandLineParseException : Exception
{
    public CommandLineParseException() { }
    public CommandLineParseException(string message) : base(message) { }
    public CommandLineParseException(string message, Exception innerException) 
        : base(message, innerException) { }
}

public static class InputValidator
{
    public static void ValidateOptions(CommandLineOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.PackageName))
            throw new CommandLineParseException("Package name is required");

        if (string.IsNullOrWhiteSpace(options.RepositoryUrl))
            throw new CommandLineParseException("Repository URL or path is required");

        if (string.IsNullOrWhiteSpace(options.PackageVersion))
            throw new CommandLineParseException("Package version is required");
    }
}

public class CommandLineParser
{
    public CommandLineOptions Parse(string[] args)
    {
        var options = new CommandLineOptions();

        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--package-name": case "-n":
                        options.PackageName = GetNextArgument(args, ref i); break;
                    case "--repository": case "-r":
                        options.RepositoryUrl = GetNextArgument(args, ref i); break;
                    case "--version": case "-v":
                        options.PackageVersion = GetNextArgument(args, ref i); break;
                    case "--help": case "-h":
                        DisplayHelp(); Environment.Exit(0); break;
                    default:
                        throw new CommandLineParseException($"Unknown option: {args[i]}");
                }
            }

            InputValidator.ValidateOptions(options);
            return options;
        }
        catch (CommandLineParseException) { throw; }
        catch (Exception ex)
        {
            throw new CommandLineParseException("Error parsing command line arguments", ex);
        }
    }

    private string GetNextArgument(string[] args, ref int index)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith("-"))
            throw new CommandLineParseException($"Option {args[index]} requires a value");
        return args[++index];
    }

    private void DisplayHelp()
    {
        Console.WriteLine("Dependency Graph Visualizer - Maven Package Analysis");
        Console.WriteLine("\nUsage:\n  dotnet run [options]");
        Console.WriteLine("\nOptions:");
        Console.WriteLine("  -n, --package-name <name>    Name of the package to analyze (required)");
        Console.WriteLine("  -r, --repository <url>       Maven repository URL (required)");
        Console.WriteLine("  -v, --version <version>      Package version (required)");
        Console.WriteLine("  -h, --help                  Show this help message");
        Console.WriteLine("\nExamples:");
        Console.WriteLine("  dotnet run -n \"org.springframework.boot\" -v \"2.7.0\" -r \"https://repo1.maven.org/maven2\"");
        Console.WriteLine("  dotnet run --package-name \"com.google.guava\" --version \"31.1-jre\" --repository \"https://repo.maven.apache.org/maven2\"");
    }
}



public class MavenDependency
{
    public string GroupId { get; set; } = string.Empty;
    public string ArtifactId { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Scope { get; set; } = "compile"; // по умолчанию
}

public class MavenService
{
    private readonly HttpClient _httpClient;

    public MavenService()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
    }

    public async Task<List<MavenDependency>> GetDependenciesAsync(CommandLineOptions options)
    {
        try
        {
            // Формируем URL для POM файла
            var pomUrl = BuildPomUrl(options);
            Console.WriteLine($"Fetching POM from: {pomUrl}");

            // Скачиваем POM файл
            var pomContent = await _httpClient.GetStringAsync(pomUrl);
            
            // Парсим зависимости
            return ParseDependenciesFromPom(pomContent);
        }
        catch (HttpRequestException ex)
        {
            throw new CommandLineParseException($"Failed to fetch POM file: {ex.Message}");
        }
        catch (Exception ex)
        {
            throw new CommandLineParseException($"Error getting dependencies: {ex.Message}");
        }
    }

    private string BuildPomUrl(CommandLineOptions options)
    {
        // Предполагаем что packageName в формате "groupId:artifactId"
        var parts = options.PackageName!.Split(':');
        if (parts.Length != 2)
        {
            throw new CommandLineParseException("Package name should be in format 'groupId:artifactId'");
        }

        var groupId = parts[0];
        var artifactId = parts[1];
        var version = options.PackageVersion;

        // Преобразуем groupId в путь (org.springframework -> org/springframework)
        var groupPath = groupId.Replace('.', '/');
        
        return $"{options.RepositoryUrl!.TrimEnd('/')}/{groupPath}/{artifactId}/{version}/{artifactId}-{version}.pom";
    }

    private List<MavenDependency> ParseDependenciesFromPom(string pomContent)
    {
        var dependencies = new List<MavenDependency>();

        try
        {
            // Простой парсинг XML - ищем теги <dependency>
            var startIndex = 0;
            
            while ((startIndex = pomContent.IndexOf("<dependency>", startIndex)) != -1)
            {
                var endIndex = pomContent.IndexOf("</dependency>", startIndex);
                if (endIndex == -1) break;

                var dependencyXml = pomContent.Substring(startIndex, endIndex - startIndex + 13);
                var dependency = ParseSingleDependency(dependencyXml);
                
                if (dependency != null)
                {
                    dependencies.Add(dependency);
                }

                startIndex = endIndex + 13;
            }
        }
        catch (Exception ex)
        {
            throw new CommandLineParseException($"Error parsing POM file: {ex.Message}");
        }

        return dependencies;
    }

    private MavenDependency? ParseSingleDependency(string dependencyXml)
    {
        try
        {
            var dependency = new MavenDependency();

            // Извлекаем groupId
            var groupIdStart = dependencyXml.IndexOf("<groupId>");
            var groupIdEnd = dependencyXml.IndexOf("</groupId>");
            if (groupIdStart != -1 && groupIdEnd != -1)
            {
                dependency.GroupId = dependencyXml.Substring(groupIdStart + 9, groupIdEnd - groupIdStart - 9);
            }

            // Извлекаем artifactId
            var artifactIdStart = dependencyXml.IndexOf("<artifactId>");
            var artifactIdEnd = dependencyXml.IndexOf("</artifactId>");
            if (artifactIdStart != -1 && artifactIdEnd != -1)
            {
                dependency.ArtifactId = dependencyXml.Substring(artifactIdStart + 12, artifactIdEnd - artifactIdStart - 12);
            }

            // Извлекаем version
            var versionStart = dependencyXml.IndexOf("<version>");
            var versionEnd = dependencyXml.IndexOf("</version>");
            if (versionStart != -1 && versionEnd != -1)
            {
                dependency.Version = dependencyXml.Substring(versionStart + 9, versionEnd - versionStart - 9);
            }

            // Извлекаем scope (необязательно)
            var scopeStart = dependencyXml.IndexOf("<scope>");
            var scopeEnd = dependencyXml.IndexOf("</scope>");
            if (scopeStart != -1 && scopeEnd != -1)
            {
                dependency.Scope = dependencyXml.Substring(scopeStart + 7, scopeEnd - scopeStart - 7);
            }

            // Пропускаем зависимости без обязательных полей
            if (string.IsNullOrEmpty(dependency.GroupId) || string.IsNullOrEmpty(dependency.ArtifactId))
            {
                return null;
            }

            return dependency;
        }
        catch (Exception)
        {
            return null;
        }
    }
}