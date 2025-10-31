// 1. СНАЧАЛА основной код (top-level statements)
try
{
    var parser = new CommandLineParser();
    var options = parser.Parse(args);
    parser.DisplayOptions(options);
    Console.WriteLine("\nDependency analysis completed successfully!");
    
    if (options.AsciiTreeMode)
        Console.WriteLine("\nASCII Tree mode is enabled (placeholder for future implementation)");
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
    public string? OutputFileName { get; set; }
    public bool AsciiTreeMode { get; set; }
    public string? FilterSubstring { get; set; }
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

        if (!string.IsNullOrWhiteSpace(options.RepositoryMode) && 
            options.RepositoryMode != "local" && options.RepositoryMode != "remote")
            throw new CommandLineParseException("Repository mode must be either 'local' or 'remote'");

        if (!string.IsNullOrWhiteSpace(options.OutputFileName))
            ValidateFileName(options.OutputFileName);
    }

    private static void ValidateFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        if (fileName.Any(c => invalidChars.Contains(c)))
            throw new CommandLineParseException($"Output file name contains invalid characters: {fileName}");

        if (string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(fileName)))
            throw new CommandLineParseException("Output file name cannot be empty");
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
                    case "--mode": case "-m":
                        options.RepositoryMode = GetNextArgument(args, ref i); break;
                    case "--version": case "-v":
                        options.PackageVersion = GetNextArgument(args, ref i); break;
                    case "--output": case "-o":
                        options.OutputFileName = GetNextArgument(args, ref i); break;
                    case "--ascii-tree": case "-a":
                        options.AsciiTreeMode = true; break;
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

    public void DisplayOptions(CommandLineOptions options)
    {
        Console.WriteLine("User-configured parameters:");
        Console.WriteLine($"  Package Name: {options.PackageName ?? "Not specified"}");
        Console.WriteLine($"  Repository URL/Path: {options.RepositoryUrl ?? "Not specified"}");
        Console.WriteLine($"  Repository Mode: {options.RepositoryMode ?? "Not specified"}");
        Console.WriteLine($"  Package Version: {options.PackageVersion ?? "Not specified"}");
        Console.WriteLine($"  Output File: {options.OutputFileName ?? "Not specified"}");
        Console.WriteLine($"  ASCII Tree Mode: {options.AsciiTreeMode}");
        Console.WriteLine($"  Filter Substring: {options.FilterSubstring ?? "Not specified"}");
    }

    private string GetNextArgument(string[] args, ref int index)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith("-"))
            throw new CommandLineParseException($"Option {args[index]} requires a value");
        return args[++index];
    }

    private void DisplayHelp()
    {
        Console.WriteLine("Dependency Graph Visualizer - Package Dependency Analysis Tool");
        Console.WriteLine("\nUsage:\n  dotnet run [options]");
        Console.WriteLine("\nOptions:");
        Console.WriteLine("  -n, --package-name <name>    Name of the package to analyze (required)");
        Console.WriteLine("  -r, --repository <url/path>  Repository URL or file path (required)");
        Console.WriteLine("  -m, --mode <local|remote>    Repository working mode");
        Console.WriteLine("  -v, --version <version>      Package version");
        Console.WriteLine("  -o, --output <filename>      Output image file name");
        Console.WriteLine("  -a, --ascii-tree            Enable ASCII tree output mode");
        Console.WriteLine("  -f, --filter <substring>     Package filter substring");
        Console.WriteLine("  -h, --help                  Show this help message");
        Console.WriteLine("\nExamples:");
        Console.WriteLine("  dotnet run -n \"Newtonsoft.Json\" -r \"https://nuget.org\" -a");
        Console.WriteLine("  dotnet run --package-name \"MyPackage\" --repository \"./local-repo\" --mode local");
    }
}