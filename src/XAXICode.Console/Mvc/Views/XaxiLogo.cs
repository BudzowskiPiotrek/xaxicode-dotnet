namespace XAXICode.Console.Mvc.Views;

public static class XaxiLogo
{
    #region Properties
    public static IReadOnlyList<string> Lines { get; } =
        [
        @"██╗  ██╗ █████╗ ██╗  ██╗██╗ ██████╗ ██████╗ ██████╗ ███████╗",
        @"╚██╗██╔╝██╔══██╗╚██╗██╔╝██║██╔════╝██╔═══██╗██╔══██╗██╔════╝",
        @" ╚███╔╝ ███████║ ╚███╔╝ ██║██║     ██║   ██║██║  ██║█████╗  ",
        @" ██╔██╗ ██╔══██║ ██╔██╗ ██║██║     ██║   ██║██║  ██║██╔══╝  ",
        @"██╔╝ ██╗██║  ██║██╔╝ ██╗██║╚██████╗╚██████╔╝██████╔╝███████╗",
        @"╚═╝  ╚═╝╚═╝  ╚═╝╚═╝  ╚═╝╚═╝ ╚═════╝ ╚═════╝ ╚═════╝ ╚══════╝"
    ];

    public static int Width => Lines.Max(line => line.Length);
    #endregion
}
