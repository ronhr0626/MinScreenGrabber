namespace ScreenGrab;

internal static class Program
{
    public static readonly string DataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MinScreenGrabber");

    private static readonly string ErrorLog = Path.Combine(DataFolder, "error.log");

    private const string ShowEventName = "MinScreenGrabber_ShowWindow";

    /// <summary>Signalled when the app is started again from the Start menu.</summary>
    public static EventWaitHandle ShowEvent { get; private set; } = null!;

    [STAThread]
    private static void Main()
    {
        // Only one copy at a time (avoids two buttons fighting over the hotkeys)
        using var mutex = new Mutex(true, "MinScreenGrabber_SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            // Already running: ask the running copy to show its window, then quit
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ShowEventName);
                existing.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                MessageBox.Show("MinScreenGrabber is already running.", "MinScreenGrabber");
            }
            return;
        }

        ShowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        // Log crashes instead of just disappearing
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportError(e.ExceptionObject as Exception);

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    private static void ReportError(Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.AppendAllText(ErrorLog, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch
        {
            // Nothing more we can do
        }

        MessageBox.Show(
            $"Something went wrong:\n\n{ex?.Message}\n\nDetails saved to:\n{ErrorLog}",
            "MinScreenGrabber", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
