#if __WASM__
using System.Runtime.InteropServices.JavaScript;
#endif

namespace LastStop;

/// <summary>The few things only the browser can do: its address bar, a chime, and keeping a phone awake on the counter.</summary>
public static partial class Link
{
#if __WASM__
    [JSImport("globalThis.laststop.address")]
    private static partial string Address();

    [JSImport("globalThis.laststop.query")]
    private static partial string Query();

    [JSImport("globalThis.laststop.chime")]
    public static partial void Chime();

    [JSImport("globalThis.laststop.awake")]
    public static partial void Awake(bool on);

    public static string? Incoming => Query();
    public static string Around(string ticket) => $"{Address()}?menu={ticket}";
#else
    public static void Chime() { }
    public static void Awake(bool on) { }
    public static string? Incoming => Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(a => a.Contains("LS1.", StringComparison.Ordinal));
    public static string Around(string ticket) => ticket;
#endif
}
