using VoxelCopter.Game;
using VoxelCopter.Missions;
using VoxelCopter.Rendering;

namespace VoxelCopter;

public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--help") || args.Contains("-h"))
            {
                PrintHelp();
                return 0;
            }

            var content = ContentPaths.FindContentRoot();

            if (args.Contains("--self-test"))
                return Game.SelfTest.Run(content);

            if (TryGetArg(args, "--screenshot", out var path))
            {
                TryGetArg(args, "--view", out var view);
                TryGetArg(args, "--mission", out var mission);
                return Capture(content, path, view ?? "title", mission);
            }

            if (Console.IsOutputRedirected || Console.IsInputRedirected)
            {
                Console.Error.WriteLine("VoxelCopter needs an interactive terminal. Use --self-test or --screenshot for headless checks.");
                return 2;
            }

            var app = new GameApp(content);
            app.Run();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("VoxelCopter failed: " + ex);
            return 1;
        }
    }

    private static int Capture(string content, string path, string view, string? mission)
    {
        var app = new GameApp(content, Path.Combine(Path.GetTempPath(), "voxelcopter-shot-save.json"));
        var screen = view.ToLowerInvariant() switch
        {
            "campaign" => Screen.Campaign,
            "help" => Screen.Help,
            "briefing" => Screen.Briefing,
            "play" or "mission" => Screen.Play,
            _ => Screen.Title
        };
        int w = 120, h = 72;
        string? mid = mission;
        if (screen is Screen.Play or Screen.Briefing) mid ??= "01-shakedown";
        var fb = app.Capture(screen, w, h, mid);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        fb.WritePpm(path);
        Console.WriteLine($"Wrote {path} ({fb.Width}x{fb.Height})");
        return 0;
    }

    private static bool TryGetArg(string[] args, string name, out string value)
    {
        value = "";
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
            {
                value = args[i + 1];
                return true;
            }
        }
        return false;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("VoxelCopter — terminal helicopter action");
        Console.WriteLine("  dotnet run --project src/VoxelCopter");
        Console.WriteLine("  --self-test              load missions and simulate");
        Console.WriteLine("  --screenshot out.ppm     dump a frame");
        Console.WriteLine("  --view title|campaign|help|briefing|play");
        Console.WriteLine("  --mission 01-shakedown");
    }
}
