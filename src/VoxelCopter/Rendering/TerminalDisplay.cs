using System.Runtime.InteropServices;
using System.Text;

namespace VoxelCopter.Rendering;

public sealed class TerminalDisplay : IDisposable
{
    private readonly StringBuilder _sb = new(64 * 1024);
    private Cell[] _prev = Array.Empty<Cell>();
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
        HideCursor();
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

        w = Math.Clamp(w, 40, 240);
        h = Math.Clamp(h, 16, 80);
        bool changed = w != Columns || h != Rows;
        Columns = w;
        Rows = h;
        return changed;
    }

    public void Present(CellBuffer cells, bool force = false)
    {
        if (cells.Width != _prevW || cells.Height != _prevH || _prev.Length != cells.Cells.Length)
        {
            force = true;
            _prev = new Cell[cells.Cells.Length];
            _prevW = cells.Width;
            _prevH = cells.Height;
        }

        _sb.Clear();
        Rgb lastFg = new(1, 2, 3);
        Rgb lastBg = new(3, 2, 1);
        bool colorInit = false;

        for (int y = 0; y < cells.Height; y++)
        {
            for (int x = 0; x < cells.Width; x++)
            {
                var c = cells[x, y];
                var p = _prev[y * cells.Width + x];
                if (!force && c.Glyph == p.Glyph && c.Fg == p.Fg && c.Bg == p.Bg)
                    continue;

                _sb.Append("\x1b[");
                _sb.Append(y + 1);
                _sb.Append(';');
                _sb.Append(x + 1);
                _sb.Append('H');

                if (!colorInit || c.Fg != lastFg)
                {
                    _sb.Append("\x1b[38;2;");
                    _sb.Append(c.Fg.R); _sb.Append(';');
                    _sb.Append(c.Fg.G); _sb.Append(';');
                    _sb.Append(c.Fg.B); _sb.Append('m');
                    lastFg = c.Fg;
                }
                if (!colorInit || c.Bg != lastBg)
                {
                    _sb.Append("\x1b[48;2;");
                    _sb.Append(c.Bg.R); _sb.Append(';');
                    _sb.Append(c.Bg.G); _sb.Append(';');
                    _sb.Append(c.Bg.B); _sb.Append('m');
                    lastBg = c.Bg;
                }
                colorInit = true;
                _sb.Append(c.Glyph);
                _prev[y * cells.Width + x] = c;
            }
        }

        if (_sb.Length == 0) return;
        var bytes = Encoding.UTF8.GetBytes(_sb.ToString());
        _stdout.Write(bytes, 0, bytes.Length);
        _stdout.Flush();
    }

    public void Dispose()
    {
        if (!_ready) return;
        var reset = Encoding.UTF8.GetBytes("\x1b[0m\x1b[?25h\x1b[2J\x1b[H");
        try
        {
            _stdout.Write(reset, 0, reset.Length);
            _stdout.Flush();
        }
        catch { /* ignore */ }
        Console.TreatControlCAsInput = false;
        _ready = false;
    }

    private void HideCursor()
    {
        var s = Encoding.UTF8.GetBytes("\x1b[?25l\x1b[2J\x1b[H");
        _stdout.Write(s, 0, s.Length);
        _stdout.Flush();
    }

    private static void EnableVt()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var handle = GetStdHandle(-11);
            if (!GetConsoleMode(handle, out uint mode)) return;
            mode |= 0x0004; // ENABLE_VIRTUAL_TERMINAL_PROCESSING
            SetConsoleMode(handle, mode);

            var hin = GetStdHandle(-10);
            if (GetConsoleMode(hin, out uint inMode))
            {
                inMode |= 0x0200; // ENABLE_VIRTUAL_TERMINAL_INPUT
                inMode &= ~0x0040u; // leave line input off if already raw; keep existing flags otherwise
                SetConsoleMode(hin, inMode);
            }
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
