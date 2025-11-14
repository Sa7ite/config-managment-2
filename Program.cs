// 1. СНАЧАЛА основной код (top-level statements)
try
{
    var parser = new CommandLineParser();
    var options = parser.Parse(args);

    var dependencyService = new DependencyService();

    if (options.RepositoryMode == "file")
    {
        // Режим тестирования с файлом
        Console.WriteLine($"Using test repository file: {options.RepositoryUrl}");
        var graph = await dependencyService.BuildDependencyGraphFromFileAsync(options);
        GraphPrinter.PrintDependencyGraph(graph, options.FilterSubstring);
    }
    else
    {
        // Режим работы с удаленным репозиторием
        Console.WriteLine($"Building dependency graph for {options.PackageName}:{options.PackageVersion}");
        var graph = await dependencyService.BuildDependencyGraphAsync(options);
        GraphPrinter.PrintDependencyGraph(graph, options.FilterSubstring);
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

// 2. ПОТОМ объявления классов

public class CommandLineOptions
{
    public string? PackageName { get; set; }
    public string? RepositoryUrl { get; set; }
    public string? RepositoryMode { get; set; }
    public string? PackageVersion { get; set; }
    public string? FilterSubstring { get; set; }
}

public class CommandLineParseException : Exception
{
    public CommandLineParseException() { }
    public CommandLineParseException(string message) : base(message) { }
    public CommandLineParseException(string message, Exception innerException) 
        : base(message, innerException) { }
}

public class DependencyNode
{
    public string GroupId { get; set; } = string.Empty;
    public string ArtifactId { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string FullName => $"{GroupId}:{ArtifactId}:{Version}";
    public List<DependencyNode> Dependencies { get; set; } = new();
    public bool Visited { get; set; }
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

        if (!string.IsNullOrWhiteSpace(options.RepositoryMode) && 
            options.RepositoryMode != "local" && options.RepositoryMode != "remote" && options.RepositoryMode != "file")
        {
            throw new CommandLineParseException("Repository mode must be either 'local', 'remote' or 'file'");
        }
    }
}

public class CommandLineParser
{
    public CommandLineOptions Parse(string[] args)
    {
        var options = new CommandLineOptions();
        options.RepositoryMode = "remote"; // режим по умолчанию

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
                    case "--mode": case "-m":
                        options.RepositoryMode = GetNextArgument(args, ref i); break;
                    case "--version": case "-v":
                        options.PackageVersion = GetNextArgument(args, ref i); break;
                    case "--filter": case "-f":
                        options.FilterSubstring = GetNextArgument(args, ref i); break;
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
        Console.WriteLine("  -r, --repository <url/path>  Repository URL or file path (required)");
        Console.WriteLine("  -m, --mode <mode>            Repository mode: remote, file (default: remote)");
        Console.WriteLine("  -v, --version <version>      Package version (required)");
        Console.WriteLine("  -f, --filter <substring>     Filter packages containing substring");
        Console.WriteLine("  -h, --help                  Show this help message");
        Console.WriteLine("\nExamples:");
        Console.WriteLine("  # Remote Maven repository");
        Console.WriteLine("  dotnet run -n \"org.springframework.boot:spring-boot-starter-web\" -v \"2.7.0\" -r \"https://repo1.maven.org/maven2\"");
        Console.WriteLine("  # Test mode with file");
        Console.WriteLine("  dotnet run -m file -r \"test-repo.txt\" -n \"A\" -v \"1.0\"");
        Console.WriteLine("  # With filter");
        Console.WriteLine("  dotnet run -n \"com.google.guava:guava\" -v \"31.1-jre\" -r \"https://repo.maven.apache.org/maven2\" -f \"test\"");
    }
}

// 3. СЕРВИС ДЛЯ ПОСТРОЕНИЯ ГРАФА ЗАВИСИМОСТЕЙ

public class DependencyService
{
    private readonly MavenService _mavenService;
    private readonly HashSet<string> _visitedPackages;
    private readonly HashSet<string> _currentPath;

    public DependencyService()
    {
        _mavenService = new MavenService();
        _visitedPackages = new HashSet<string>();
        _currentPath = new HashSet<string>();
    }

    // Основной метод для построения графа из Maven репозитория
    public async Task<DependencyNode> BuildDependencyGraphAsync(CommandLineOptions options)
    {
        _visitedPackages.Clear();
        _currentPath.Clear();
        
        var parts = options.PackageName!.Split(':');
        if (parts.Length != 2)
            throw new CommandLineParseException("Package name should be in format 'groupId:artifactId'");

        return await BuildDependencyGraphRecursiveAsync(parts[0], parts[1], options.PackageVersion!, options);
    }

    // Рекурсивный DFS поиск зависимостей
    private async Task<DependencyNode> BuildDependencyGraphRecursiveAsync(string groupId, string artifactId, string version, CommandLineOptions options)
    {
        var packageKey = $"{groupId}:{artifactId}:{version}";
        
        // Проверка циклических зависимостей
        if (_currentPath.Contains(packageKey))
        {
            Console.WriteLine($"  ⚠️  Cyclic dependency detected: {packageKey}");
            return new DependencyNode { GroupId = groupId, ArtifactId = artifactId, Version = version };
        }

        // Проверка уже посещенных пакетов (кеширование)
        if (_visitedPackages.Contains(packageKey))
        {
            return new DependencyNode { GroupId = groupId, ArtifactId = artifactId, Version = version };
        }

        _visitedPackages.Add(packageKey);
        _currentPath.Add(packageKey);

        Console.WriteLine($"🔍 Analyzing: {packageKey}");

        var node = new DependencyNode 
        { 
            GroupId = groupId, 
            ArtifactId = artifactId, 
            Version = version 
        };

        try
        {
            // Получаем прямые зависимости
            var tempOptions = new CommandLineOptions
            {
                PackageName = $"{groupId}:{artifactId}",
                PackageVersion = version,
                RepositoryUrl = options.RepositoryUrl
            };

            var dependencies = await _mavenService.GetDependenciesAsync(tempOptions);

            // Рекурсивно обрабатываем каждую зависимость
            foreach (var dependency in dependencies)
            {
                // Применяем фильтр (если задан)
                if (!string.IsNullOrEmpty(options.FilterSubstring) &&
                    (dependency.GroupId.Contains(options.FilterSubstring) || 
                     dependency.ArtifactId.Contains(options.FilterSubstring)))
                {
                    Console.WriteLine($"  🚫 Filtered out: {dependency.GroupId}:{dependency.ArtifactId}:{dependency.Version}");
                    continue;
                }

                var childNode = await BuildDependencyGraphRecursiveAsync(
                    dependency.GroupId, 
                    dependency.ArtifactId, 
                    dependency.Version, 
                    options);

                node.Dependencies.Add(childNode);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  ❌ Failed to get dependencies for {packageKey}: {ex.Message}");
        }

        _currentPath.Remove(packageKey);
        return node;
    }

    // Метод для работы с тестовыми файлами
    public async Task<DependencyNode> BuildDependencyGraphFromFileAsync(CommandLineOptions options)
    {
        _visitedPackages.Clear();
        _currentPath.Clear();

        if (!File.Exists(options.RepositoryUrl))
            throw new CommandLineParseException($"Test repository file not found: {options.RepositoryUrl}");

        var fileContent = await File.ReadAllTextAsync(options.RepositoryUrl);
        var dependenciesMap = ParseTestRepositoryFile(fileContent);

        return BuildDependencyGraphFromFileRecursive(options.PackageName!, options.PackageVersion!, dependenciesMap, options);
    }

    private DependencyNode BuildDependencyGraphFromFileRecursive(string packageName, string version, 
        Dictionary<string, List<(string, string)>> dependenciesMap, CommandLineOptions options)
    {
        var packageKey = $"{packageName}:{version}";

        // Проверка циклических зависимостей
        if (_currentPath.Contains(packageKey))
        {
            Console.WriteLine($"  ⚠️  Cyclic dependency detected: {packageKey}");
            return new DependencyNode { GroupId = packageName, ArtifactId = "", Version = version };
        }

        if (_visitedPackages.Contains(packageKey))
        {
            return new DependencyNode { GroupId = packageName, ArtifactId = "", Version = version };
        }

        _visitedPackages.Add(packageKey);
        _currentPath.Add(packageKey);

        Console.WriteLine($"🔍 Analyzing: {packageKey}");

        var parts = packageName.Split(':');
        var node = new DependencyNode 
        { 
            GroupId = parts.Length > 0 ? parts[0] : packageName,
            ArtifactId = parts.Length > 1 ? parts[1] : "",
            Version = version
        };

        if (dependenciesMap.TryGetValue(packageKey, out var dependencies))
        {
            foreach (var (depName, depVersion) in dependencies)
            {
                // Применяем фильтр
                if (!string.IsNullOrEmpty(options.FilterSubstring) &&
                    depName.Contains(options.FilterSubstring))
                {
                    Console.WriteLine($"  🚫 Filtered out: {depName}:{depVersion}");
                    continue;
                }

                var childNode = BuildDependencyGraphFromFileRecursive(depName, depVersion, dependenciesMap, options);
                node.Dependencies.Add(childNode);
            }
        }

        _currentPath.Remove(packageKey);
        return node;
    }

    private Dictionary<string, List<(string, string)>> ParseTestRepositoryFile(string content)
    {
        var dependenciesMap = new Dictionary<string, List<(string, string)>>();
        var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();
            if (string.IsNullOrEmpty(trimmedLine) || trimmedLine.StartsWith("#"))
                continue;

            var parts = trimmedLine.Split("->", StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
                continue;

            var source = parts[0].Trim();
            var target = parts[1].Trim();

            if (!dependenciesMap.ContainsKey(source))
                dependenciesMap[source] = new List<(string, string)>();

            var targetParts = target.Split(':', StringSplitOptions.RemoveEmptyEntries);
            if (targetParts.Length == 2)
            {
                dependenciesMap[source].Add((targetParts[0].Trim(), targetParts[1].Trim()));
            }
        }

        return dependenciesMap;
    }
}

// 4. СЕРВИС ДЛЯ РАБОТЫ С MAVEN (из этапа 2)

public class MavenDependency
{
    public string GroupId { get; set; } = string.Empty;
    public string ArtifactId { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Scope { get; set; } = "compile";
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
            var pomUrl = BuildPomUrl(options);
            var pomContent = await _httpClient.GetStringAsync(pomUrl);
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
        var parts = options.PackageName!.Split(':');
        if (parts.Length != 2)
            throw new CommandLineParseException("Package name should be in format 'groupId:artifactId'");

        var groupId = parts[0];
        var artifactId = parts[1];
        var version = options.PackageVersion;

        var groupPath = groupId.Replace('.', '/');
        return $"{options.RepositoryUrl!.TrimEnd('/')}/{groupPath}/{artifactId}/{version}/{artifactId}-{version}.pom";
    }

    private List<MavenDependency> ParseDependenciesFromPom(string pomContent)
    {
        var dependencies = new List<MavenDependency>();
        var startIndex = 0;

        while ((startIndex = pomContent.IndexOf("<dependency>", startIndex)) != -1)
        {
            var endIndex = pomContent.IndexOf("</dependency>", startIndex);
            if (endIndex == -1) break;

            var dependencyXml = pomContent.Substring(startIndex, endIndex - startIndex + 13);
            var dependency = ParseSingleDependency(dependencyXml);

            if (dependency != null)
                dependencies.Add(dependency);

            startIndex = endIndex + 13;
        }

        return dependencies;
    }

    private MavenDependency? ParseSingleDependency(string dependencyXml)
    {
        try
        {
            var dependency = new MavenDependency();

            var groupIdStart = dependencyXml.IndexOf("<groupId>");
            var groupIdEnd = dependencyXml.IndexOf("</groupId>");
            if (groupIdStart != -1 && groupIdEnd != -1)
                dependency.GroupId = dependencyXml.Substring(groupIdStart + 9, groupIdEnd - groupIdStart - 9);

            var artifactIdStart = dependencyXml.IndexOf("<artifactId>");
            var artifactIdEnd = dependencyXml.IndexOf("</artifactId>");
            if (artifactIdStart != -1 && artifactIdEnd != -1)
                dependency.ArtifactId = dependencyXml.Substring(artifactIdStart + 12, artifactIdEnd - artifactIdStart - 12);

            var versionStart = dependencyXml.IndexOf("<version>");
            var versionEnd = dependencyXml.IndexOf("</version>");
            if (versionStart != -1 && versionEnd != -1)
                dependency.Version = dependencyXml.Substring(versionStart + 9, versionEnd - versionStart - 9);

            if (string.IsNullOrEmpty(dependency.GroupId) || string.IsNullOrEmpty(dependency.ArtifactId))
                return null;

            return dependency;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

// 5. ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ ДЛЯ ВЫВОДА

public static class GraphPrinter
{
    public static void PrintDependencyGraph(DependencyNode node, string? filterSubstring, int depth = 0)
    {
        if (depth == 0)
        {
            Console.WriteLine($"\n📊 Dependency Graph:");
            if (!string.IsNullOrEmpty(filterSubstring))
                Console.WriteLine($"   Filter: packages containing '{filterSubstring}' are excluded");
        }

        var indent = new string(' ', depth * 2);
        Console.WriteLine($"{indent}└── {node.GroupId}:{node.ArtifactId}:{node.Version}");

        foreach (var dependency in node.Dependencies)
        {
            PrintDependencyGraph(dependency, filterSubstring, depth + 1);
        }
    }
}