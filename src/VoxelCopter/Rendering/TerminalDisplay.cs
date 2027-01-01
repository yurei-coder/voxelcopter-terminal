using System.Runtime.InteropServices;
using System.Text;

namespace VoxelCopter.Rendering;

/// <summary>
/// Screen layer: a cell buffer with a diff against what the console already shows.
/// Changed cells are emitted as VT sequences and written once per frame.
/// </summary>
public sealed class TerminalDisplay : IDisposable
{
    private readonly StringBuilder _sb = new(64 * 1024);
    private Cell[] _front = Array.Empty<Cell>();
    private int _prevW, _prevH;
    private bool _ready;
    private readonly Stream _stdout;

    public int Columns { get; private set; } = 80;
    public int Rows { get; private set; } = 24;

    public TerminalDisplay()
    {
        _stdout = Console.OpenStandardOutput();
        Console.OutputEncoding = Encoding.UTF8;
        Console.TreatControlCAsInput = true;
        EnableVt();
        WriteRaw("\x1b[?1049h\x1b[?25l");
        QuerySize();
        _ready = true;
    }

    public bool QuerySize()
    {
        int w, h;
        try
        {
            w = Console.WindowWidth;
            h = Console.WindowHeight;
        }
        catch
        {
            w = 80;
            h = 24;
        }

        w = Math.Clamp(w, 40, 320);
        h = Math.Clamp(h, 16, 100);
        bool changed = w != Columns || h != Rows;
        Columns = w;
        Rows = h;
        if (changed)
        {
            // An empty front buffer forces a full repaint after a resize.
            _front = Array.Empty<Cell>();
            _prevW = 0;
            _prevH = 0;
            WriteRaw("\x1b[?25l");
        }
        return changed;
    }

    public void HideCursor()
    {
        WriteRaw("\x1b[?25l");
    }

    public void Present(CellBuffer cells, bool force = false)
    {
        if (cells.Width != _prevW || cells.Height != _prevH || _front.Length != cells.Cells.Length)
        {
            force = true;
            _front = new Cell[cells.Cells.Length];
            _prevW = cells.Width;
            _prevH = cells.Height;
        }

        _sb.Clear();
        int cx = -1, cy = -1;
        Rgb? fg = null, bg = null;
        int last = Math.Max(0, cells.Cells.Length - 1); // skip the bottom-right cell; some consoles scroll

        for (int i = 0; i < last; i++)
        {
            var c = cells.Cells[i];
            if (!force && Same(c, _front[i]))
                continue;

            int x = i % cells.Width;
            int y = i / cells.Width;
            if (cx != x || cy != y)
            {
                _sb.Append("\x1b[");
                _sb.Append(y + 1);
                _sb.Append(';');
                _sb.Append(x + 1);
                _sb.Append('H');
            }
            if (fg is null || c.Fg != fg.Value)
            {
                _sb.Append("\x1b[38;2;");
                _sb.Append(c.Fg.R); _sb.Append(';');
                _sb.Append(c.Fg.G); _sb.Append(';');
                _sb.Append(c.Fg.B); _sb.Append('m');
                fg = c.Fg;
            }
            if (bg is null || c.Bg != bg.Value)
            {
                _sb.Append("\x1b[48;2;");
                _sb.Append(c.Bg.R); _sb.Append(';');
                _sb.Append(c.Bg.G); _sb.Append(';');
                _sb.Append(c.Bg.B); _sb.Append('m');
                bg = c.Bg;
            }
            _sb.Append(c.Glyph);
            _front[i] = c;
            cx = x + 1;
            cy = y;
        }

        if (_sb.Length == 0) return;
        var bytes = Encoding.UTF8.GetBytes(_sb.ToString());
        _stdout.Write(bytes, 0, bytes.Length);
        _stdout.Flush();
    }

    public void Dispose()
    {
        if (!_ready) return;
        try
        {
            WriteRaw("\x1b[0m\x1b[?25h\x1b[?1049l");
        }
        catch { /* ignore */ }
        Console.TreatControlCAsInput = false;
        _ready = false;
    }

    private void WriteRaw(string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        _stdout.Write(bytes, 0, bytes.Length);
        _stdout.Flush();
    }

    private static bool Same(Cell a, Cell b) => a.Glyph == b.Glyph && a.Fg == b.Fg && a.Bg == b.Bg;

    private static void EnableVt()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var handle = GetStdHandle(-11);
            if (!GetConsoleMode(handle, out uint mode)) return;
            mode |= 0x0004; // ENABLE_VIRTUAL_TERMINAL_PROCESSING
            SetConsoleMode(handle, mode);
        }
        catch
        {
            // Older consoles still run; VT may already be on in Windows Terminal.
        }
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int nStdHandle);
    [DllImport("kernel32.dll")] private static extern bool GetConsoleMode(IntPtr h, out uint mode);
    [DllImport("kernel32.dll")] private static extern bool SetConsoleMode(IntPtr h, uint mode);
}
